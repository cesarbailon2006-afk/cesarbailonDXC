using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Services;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para la tabla ReglasCategoria. CRUD completo + reorder + cache invalidation.
/// </summary>
public class ReglaCategoriaDAO
{
    private readonly DbConnection _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ReglaCategoriaDAO> _logger;
    private readonly CacheInvalidator _invalidator;
    private const string CacheKey = "reglas_categoria_all";

    // Prefijo usado por Validador_solicitud para el cache por categoria.
    private const string CacheKeyValidadorPrefijo = "ReglasCat_";

    public ReglaCategoriaDAO(DbConnection db, IMemoryCache cache, ILogger<ReglaCategoriaDAO> logger, CacheInvalidator invalidator)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
        _invalidator = invalidator;
    }

    /// <summary>
    /// Devuelve las reglas activas para una categoria concreta, cacheadas.
    /// Es la entrada caliente del validador para reglas de tipo CATEGORIA.
    /// </summary>
    public async Task<List<ReglaCategoria>> ObtenerReglasPorCategoriaAsync(string categoria)
    {
        var todas = await ObtenerTodasActivasAsync();
        return todas
            .Where(r => string.Equals(r.Categoria, categoria, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public async Task<List<ReglaCategoria>> ObtenerTodasAsync()
    {
        var reglas = new List<ReglaCategoria>();

        const string query = @"
            SELECT IdReglaCategoria, Codigo, Categoria, TipoValidacion, Severidad, Descripcion,
                   Parametro1, Parametro2, AplicaATurno, Activa, Orden
            FROM ReglasCategoria
            ORDER BY Categoria, Orden";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
            reglas.Add(Mapear(reader));

        return reglas;
    }

    public async Task<ReglaCategoria?> ObtenerPorIdAsync(int idRegla)
    {
        const string query = @"
            SELECT IdReglaCategoria, Codigo, Categoria, TipoValidacion, Severidad, Descripcion,
                   Parametro1, Parametro2, AplicaATurno, Activa, Orden
            FROM ReglasCategoria
            WHERE IdReglaCategoria = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Mapear(reader) : null;
    }

    public async Task<int> CrearAsync(ReglaCategoria regla)
    {
        const string sql = AuditContextMarker.SetSql + @"
            INSERT INTO ReglasCategoria
                (Codigo, Categoria, TipoValidacion, Severidad, Descripcion,
                 Parametro1, Parametro2, AplicaATurno, Activa, Orden)
            OUTPUT INSERTED.IdReglaCategoria
            VALUES
                (@Codigo, @Categoria, @TipoValidacion, @Severidad, @Descripcion,
                 @Parametro1, @Parametro2, @AplicaATurno, @Activa,
                 CASE WHEN @Orden = 0
                      THEN ISNULL((SELECT MAX(Orden) FROM ReglasCategoria WHERE Categoria = @Categoria), 0) + 1
                      ELSE @Orden END);";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        AnadirParametros(cmd, regla);

        var idGenerado = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        InvalidarCache(regla.Categoria);
        return idGenerado;
    }

    public async Task<ReglaCategoria?> EliminarAsync(int idRegla)
    {
        var regla = await ObtenerPorIdAsync(idRegla);
        if (regla == null) return null;

        const string sql = AuditContextMarker.SetSql + "DELETE FROM ReglasCategoria WHERE IdReglaCategoria = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache(regla.Categoria);
        return filas > 0 ? regla : null;
    }

    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa, string categoria)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasCategoria SET Activa = @Valor WHERE IdReglaCategoria = @IdRegla",
            new[] { ("@Valor", (object)activa) },
            idRegla, categoria);
    }

    public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad, string categoria)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasCategoria SET Severidad = @Valor WHERE IdReglaCategoria = @IdRegla",
            new[] { ("@Valor", (object)severidad) },
            idRegla, categoria);
    }

    /// <summary>
    /// Actualiza la descripcion de una regla por categoria. Tras el UPDATE,
    /// invalida los caches para que las siguientes validaciones de solicitud
    /// muestren el texto nuevo en sus <c>ValidationError</c>.
    /// </summary>
    public async Task<bool> ActualizarDescripcionAsync(int idRegla, string descripcion, string categoria)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasCategoria SET Descripcion = @Valor WHERE IdReglaCategoria = @IdRegla",
            new[] { ("@Valor", (object)descripcion) },
            idRegla, categoria);
    }

    public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2, string categoria)
    {
        const string query = AuditContextMarker.SetSql + @"
            UPDATE ReglasCategoria
            SET Parametro1 = @P1, Parametro2 = @P2
            WHERE IdReglaCategoria = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@P1",
            string.IsNullOrWhiteSpace(parametro1) ? DBNull.Value : parametro1);
        cmd.Parameters.AddWithValue("@P2",
            string.IsNullOrWhiteSpace(parametro2) ? DBNull.Value : parametro2);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache(categoria);
        return filas > 0;
    }

    public async Task<int> ActualizarOrdenBatchAsync(IDictionary<int, int> nuevosOrdenes, string? categoriaAffected = null)
    {
        if (nuevosOrdenes.Count == 0) return 0;

        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tx = (SqlTransaction)await connection.BeginTransactionAsync();

        var filas = 0;
        try
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasCategoria SET Orden = @Orden WHERE IdReglaCategoria = @IdRegla";
            foreach (var (id, orden) in nuevosOrdenes)
            {
                using var cmd = new SqlCommand(sql, connection, tx);
                cmd.Parameters.AddWithValue("@Orden", orden);
                cmd.Parameters.AddWithValue("@IdRegla", id);
                filas += await cmd.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Fallo en reorden batch de ReglasCategoria ({Cantidad} filas, categoria {Categoria}); rollback aplicado",
                nuevosOrdenes.Count, categoriaAffected);
            await tx.RollbackAsync();
            throw;
        }

        if (filas > 0) InvalidarCache(categoriaAffected);
        return filas;
    }

    private async Task<bool> EjecutarActualizacionAsync(
        string sql, (string Nombre, object Valor)[] parametros, int idRegla, string categoria)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        foreach (var (nombre, valor) in parametros)
            cmd.Parameters.AddWithValue(nombre, valor);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache(categoria);
        return filas > 0;
    }

    private void InvalidarCache(string? categoria)
    {
        _cache.Remove(CacheKey);
        if (!string.IsNullOrWhiteSpace(categoria))
            _cache.Remove($"{CacheKeyValidadorPrefijo}{categoria}");
        // Token global por si hay otras categorias cacheadas en paralelo o
        // si el evento dispara invalidacion en cascada (descripcion comun).
        _invalidator.InvalidateAll();
    }

    private async Task<List<ReglaCategoria>> ObtenerTodasActivasAsync()
    {
        return await _cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.AddExpirationToken(_invalidator.RulesToken);

            var reglas = new List<ReglaCategoria>();

            const string query = @"
                SELECT IdReglaCategoria, Codigo, Categoria, TipoValidacion, Severidad, Descripcion,
                       Parametro1, Parametro2, AplicaATurno, Activa, Orden
                FROM ReglasCategoria
                WHERE Activa = 1
                ORDER BY Orden";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(query, connection);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
                reglas.Add(Mapear(reader));

            return reglas;
        }) ?? new List<ReglaCategoria>();
    }

    private static void AnadirParametros(SqlCommand cmd, ReglaCategoria r)
    {
        cmd.Parameters.AddWithValue("@Codigo", r.Codigo ?? string.Empty);
        cmd.Parameters.AddWithValue("@Categoria", r.Categoria ?? string.Empty);
        cmd.Parameters.AddWithValue("@TipoValidacion", r.TipoValidacion ?? string.Empty);
        cmd.Parameters.AddWithValue("@Severidad", r.Severidad ?? "WARNING");
        cmd.Parameters.AddWithValue("@Descripcion", r.Descripcion ?? string.Empty);
        cmd.Parameters.AddWithValue("@Parametro1",
            string.IsNullOrWhiteSpace(r.Parametro1) ? DBNull.Value : (object)r.Parametro1);
        cmd.Parameters.AddWithValue("@Parametro2",
            string.IsNullOrWhiteSpace(r.Parametro2) ? DBNull.Value : (object)r.Parametro2);
        cmd.Parameters.AddWithValue("@AplicaATurno",
            string.IsNullOrWhiteSpace(r.AplicaATurno) ? DBNull.Value : (object)r.AplicaATurno);
        cmd.Parameters.AddWithValue("@Activa", r.Activa);
        cmd.Parameters.AddWithValue("@Orden", r.Orden);
    }

    private static ReglaCategoria Mapear(SqlDataReader reader)
    {
        return new ReglaCategoria
        {
            IdReglaCategoria = reader.GetInt32(0),
            Codigo = reader.GetString(1),
            Categoria = reader.GetString(2),
            TipoValidacion = reader.GetString(3),
            Severidad = reader.GetString(4),
            Descripcion = reader.GetString(5),
            Parametro1 = reader.IsDBNull(6) ? null : reader.GetString(6),
            Parametro2 = reader.IsDBNull(7) ? null : reader.GetString(7),
            AplicaATurno = reader.IsDBNull(8) ? null : reader.GetString(8),
            Activa = reader.GetBoolean(9),
            Orden = reader.GetInt32(10)
        };
    }
}
