using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Services;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para la tabla ReglasValidacion (reglas generales).
/// Maneja CRUD completo + reorder + cache invalidation para el validador.
/// </summary>
public class ReglaValidacionDAO
{
    private readonly DbConnection _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ReglaValidacionDAO> _logger;
    private readonly CacheInvalidator _invalidator;
    private const string CacheKey = "reglas_validacion";

    // Clave usada por Validador_solicitud para su cache de reglas genericas.
    // Debe invalidarse a la par cuando se activa/desactiva una regla.
    private const string CacheKeyValidador = "ReglasGenericas";

    public ReglaValidacionDAO(DbConnection db, IMemoryCache cache, ILogger<ReglaValidacionDAO> logger, CacheInvalidator invalidator)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
        _invalidator = invalidator;
    }

    /// <summary>
    /// Obtiene todas las reglas activas, cacheadas 10 minutos.
    /// </summary>
    public async Task<List<ReglaValidacion>> ObtenerReglasActivasAsync()
    {
        return await _cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            // Cualquier write llama a InvalidateAll() y evicta esto en O(1).
            entry.AddExpirationToken(_invalidator.RulesToken);

            var reglas = new List<ReglaValidacion>();

            const string query = @"
                SELECT IdRegla, Codigo, Campo, Tabla, Severidad, Descripcion,
                       TipoValidacion, CampoRuta, Parametro1, Parametro2, Activa, Orden
                FROM ReglasValidacion
                WHERE Activa = 1
                ORDER BY Orden";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(query, connection);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
                reglas.Add(Mapear(reader));

            return reglas;
        }) ?? new List<ReglaValidacion>();
    }

    /// <summary>
    /// Devuelve TODAS las reglas (activas e inactivas), sin cache.
    /// </summary>
    public async Task<List<ReglaValidacion>> ObtenerTodasAsync()
    {
        var reglas = new List<ReglaValidacion>();

        const string query = @"
            SELECT IdRegla, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, CampoRuta, Parametro1, Parametro2, Activa, Orden
            FROM ReglasValidacion
            ORDER BY Orden";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
            reglas.Add(Mapear(reader));

        return reglas;
    }

    public async Task<ReglaValidacion?> ObtenerPorIdAsync(int idRegla)
    {
        const string query = @"
            SELECT IdRegla, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, CampoRuta, Parametro1, Parametro2, Activa, Orden
            FROM ReglasValidacion
            WHERE IdRegla = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Mapear(reader) : null;
    }

    /// <summary>
    /// Inserta una nueva regla. Si Orden es 0, se calcula como MAX+1.
    /// Devuelve el IdRegla generado.
    /// </summary>
    public async Task<int> CrearAsync(ReglaValidacion regla)
    {
        const string sql = AuditContextMarker.SetSql + @"
            INSERT INTO ReglasValidacion
                (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
                 CampoRuta, Parametro1, Parametro2, Activa, Orden)
            OUTPUT INSERTED.IdRegla
            VALUES
                (@Codigo, @Campo, @Tabla, @Severidad, @Descripcion, @TipoValidacion,
                 @CampoRuta, @Parametro1, @Parametro2, @Activa,
                 CASE WHEN @Orden = 0
                      THEN ISNULL((SELECT MAX(Orden) FROM ReglasValidacion), 0) + 1
                      ELSE @Orden END);";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        AnadirParametros(cmd, regla);

        var idGenerado = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        InvalidarCache();
        return idGenerado;
    }

    /// <summary>
    /// Elimina una regla. Devuelve el registro tal como estaba antes (para auditoria)
    /// o null si no existia.
    /// </summary>
    public async Task<ReglaValidacion?> EliminarAsync(int idRegla)
    {
        var regla = await ObtenerPorIdAsync(idRegla);
        if (regla == null) return null;

        const string sql = AuditContextMarker.SetSql + "DELETE FROM ReglasValidacion WHERE IdRegla = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache();
        return filas > 0 ? regla : null;
    }

    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasValidacion SET Activa = @Valor WHERE IdRegla = @IdRegla",
            new[] { ("@Valor", (object)activa) },
            idRegla);
    }

    public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasValidacion SET Severidad = @Valor WHERE IdRegla = @IdRegla",
            new[] { ("@Valor", (object)severidad) },
            idRegla);
    }

    /// <summary>
    /// Actualiza la descripcion de una regla. Tras el UPDATE, invalida los
    /// caches para que la siguiente <c>ValidarAsync(s)</c> use el texto nuevo
    /// en los <c>ValidationError</c> que devuelva.
    /// </summary>
    public async Task<bool> ActualizarDescripcionAsync(int idRegla, string descripcion)
    {
        return await EjecutarActualizacionAsync(
            AuditContextMarker.SetSql + "UPDATE ReglasValidacion SET Descripcion = @Valor WHERE IdRegla = @IdRegla",
            new[] { ("@Valor", (object)descripcion) },
            idRegla);
    }

    public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2)
    {
        const string query = AuditContextMarker.SetSql + @"
            UPDATE ReglasValidacion
            SET Parametro1 = @P1, Parametro2 = @P2
            WHERE IdRegla = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@P1",
            string.IsNullOrWhiteSpace(parametro1) ? DBNull.Value : parametro1);
        cmd.Parameters.AddWithValue("@P2",
            string.IsNullOrWhiteSpace(parametro2) ? DBNull.Value : parametro2);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache();
        return filas > 0;
    }

    /// <summary>
    /// Actualiza el campo Orden de varias reglas a la vez en una transaccion.
    /// Usado por el reorder drag-and-drop.
    /// </summary>
    public async Task<int> ActualizarOrdenBatchAsync(IDictionary<int, int> nuevosOrdenes)
    {
        if (nuevosOrdenes.Count == 0) return 0;

        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tx = (SqlTransaction)await connection.BeginTransactionAsync();

        var filas = 0;
        try
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasValidacion SET Orden = @Orden WHERE IdRegla = @IdRegla";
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
                "Fallo en reorden batch de ReglasValidacion ({Cantidad} filas); rollback aplicado",
                nuevosOrdenes.Count);
            await tx.RollbackAsync();
            throw;
        }

        if (filas > 0) InvalidarCache();
        return filas;
    }

    // =========================================================
    // Helpers
    // =========================================================

    private async Task<bool> EjecutarActualizacionAsync(
        string sql, (string Nombre, object Valor)[] parametros, int idRegla)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        foreach (var (nombre, valor) in parametros)
            cmd.Parameters.AddWithValue(nombre, valor);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) InvalidarCache();
        return filas > 0;
    }

    private void InvalidarCache()
    {
        // Eliminacion explicita de las claves conocidas (rapido y permite a
        // los tests verificar el estado del cache sin esperar al token).
        _cache.Remove(CacheKey);
        _cache.Remove(CacheKeyValidador);
        // Y disparo el token global por si hubiera otros caches dinamicos
        // dependientes de reglas (NLP por hash de comentario, etc.) que se
        // hayan poblado en paralelo.
        _invalidator.InvalidateAll();
    }

    private static void AnadirParametros(SqlCommand cmd, ReglaValidacion r)
    {
        cmd.Parameters.AddWithValue("@Codigo", r.Codigo ?? string.Empty);
        cmd.Parameters.AddWithValue("@Campo", r.Campo ?? string.Empty);
        cmd.Parameters.AddWithValue("@Tabla", r.Tabla ?? string.Empty);
        cmd.Parameters.AddWithValue("@Severidad", r.Severidad ?? "WARNING");
        cmd.Parameters.AddWithValue("@Descripcion", r.Descripcion ?? string.Empty);
        cmd.Parameters.AddWithValue("@TipoValidacion", r.TipoValidacion ?? string.Empty);
        cmd.Parameters.AddWithValue("@CampoRuta", r.CampoRuta ?? string.Empty);
        cmd.Parameters.AddWithValue("@Parametro1",
            string.IsNullOrWhiteSpace(r.Parametro1) ? DBNull.Value : (object)r.Parametro1);
        cmd.Parameters.AddWithValue("@Parametro2",
            string.IsNullOrWhiteSpace(r.Parametro2) ? DBNull.Value : (object)r.Parametro2);
        cmd.Parameters.AddWithValue("@Activa", r.Activa);
        cmd.Parameters.AddWithValue("@Orden", r.Orden);
    }

    private static ReglaValidacion Mapear(SqlDataReader reader)
    {
        return new ReglaValidacion
        {
            IdRegla = reader.GetInt32(0),
            Codigo = reader.GetString(1),
            Campo = reader.GetString(2),
            Tabla = reader.GetString(3),
            Severidad = reader.GetString(4),
            Descripcion = reader.GetString(5),
            TipoValidacion = reader.GetString(6),
            CampoRuta = reader.GetString(7),
            Parametro1 = reader.IsDBNull(8) ? null : reader.GetString(8),
            Parametro2 = reader.IsDBNull(9) ? null : reader.GetString(9),
            Activa = reader.GetBoolean(10),
            Orden = reader.GetInt32(11)
        };
    }
}
