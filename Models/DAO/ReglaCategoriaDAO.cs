using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para leer las reglas de validacion por categoria desde la tabla ReglasCategoria.
/// Carga TODAS las reglas activas en una sola query y las cachea 10 minutos.
/// El filtrado por categoria se hace en memoria.
/// </summary>
public class ReglaCategoriaDAO
{
    private readonly DbConnection _db;
    private readonly IMemoryCache _cache;
    private const string CacheKey = "reglas_categoria_all";

    // Prefijo usado por Validador_solicitud para el cache por categoria.
    private const string CacheKeyValidadorPrefijo = "ReglasCat_";

    public ReglaCategoriaDAO(DbConnection db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    /// <summary>
    /// Obtiene todas las reglas activas para una categoria especifica.
    /// Internamente carga todas las reglas del cache y filtra en memoria.
    /// </summary>
    public async Task<List<ReglaCategoria>> ObtenerReglasPorCategoriaAsync(string categoria)
    {
        var todas = await ObtenerTodasActivasAsync();
        return todas
            .Where(r => string.Equals(r.Categoria, categoria, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Devuelve TODAS las reglas (activas e inactivas) para la vista de
    /// administracion. No se cachea.
    /// </summary>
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
        {
            reglas.Add(new ReglaCategoria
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
            });
        }

        return reglas;
    }

    /// <summary>
    /// Cambia el estado Activa de una regla de categoria.
    /// </summary>
    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa, string categoria)
    {
        return await EjecutarActualizacionAsync(
            "UPDATE ReglasCategoria SET Activa = @Valor WHERE IdReglaCategoria = @IdRegla",
            new[] { ("@Valor", (object)activa) },
            idRegla, categoria);
    }

    /// <summary>
    /// Cambia la severidad de una regla de categoria.
    /// </summary>
    public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad, string categoria)
    {
        return await EjecutarActualizacionAsync(
            "UPDATE ReglasCategoria SET Severidad = @Valor WHERE IdReglaCategoria = @IdRegla",
            new[] { ("@Valor", (object)severidad) },
            idRegla, categoria);
    }

    /// <summary>
    /// Cambia los parametros de una regla de categoria.
    /// </summary>
    public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2, string categoria)
    {
        const string query = @"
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

        if (filas > 0)
            InvalidarCache(categoria);

        return filas > 0;
    }

    /// <summary>
    /// Helper interno para los UPDATEs de una sola columna sobre una regla
    /// de categoria. Invalida las caches relevantes si se modifico alguna fila.
    /// </summary>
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

        if (filas > 0)
            InvalidarCache(categoria);

        return filas > 0;
    }

    private void InvalidarCache(string categoria)
    {
        _cache.Remove(CacheKey);
        if (!string.IsNullOrWhiteSpace(categoria))
            _cache.Remove($"{CacheKeyValidadorPrefijo}{categoria}");
    }

    private async Task<List<ReglaCategoria>> ObtenerTodasActivasAsync()
    {
        return await _cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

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
            {
                reglas.Add(new ReglaCategoria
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
                });
            }

            return reglas;
        }) ?? new List<ReglaCategoria>();
    }
}
