using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para leer las reglas de validacion desde la tabla ReglasValidacion en Azure SQL.
/// Solo lee reglas activas, ordenadas por el campo Orden.
/// Los resultados se cachean en memoria durante 10 minutos.
/// </summary>
public class ReglaValidacionDAO
{
    private readonly DbConnection _db;
    private readonly IMemoryCache _cache;
    private const string CacheKey = "reglas_validacion";

    // Clave usada por Validador_solicitud para su cache de reglas genericas.
    // Debe invalidarse a la par cuando se activa/desactiva una regla.
    private const string CacheKeyValidador = "ReglasGenericas";

    public ReglaValidacionDAO(DbConnection db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    /// <summary>
    /// Obtiene todas las reglas de validacion activas desde la base de datos.
    /// </summary>
    public async Task<List<ReglaValidacion>> ObtenerReglasActivasAsync()
    {
        return await _cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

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
            {
                reglas.Add(new ReglaValidacion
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
                });
            }

            return reglas;
        }) ?? new List<ReglaValidacion>();
    }

    /// <summary>
    /// Obtiene TODAS las reglas (activas e inactivas) para la vista de
    /// administracion. No se cachea: los managers necesitan estado en vivo.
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
        {
            reglas.Add(new ReglaValidacion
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
            });
        }

        return reglas;
    }

    /// <summary>
    /// Cambia el estado Activa de una regla. Invalida la cache local y la
    /// cache del validador para que el cambio surta efecto inmediato.
    /// Devuelve true si se actualizo un registro.
    /// </summary>
    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
    {
        return await EjecutarActualizacionAsync(
            "UPDATE ReglasValidacion SET Activa = @Valor WHERE IdRegla = @IdRegla",
            new[] { ("@Valor", (object)activa) },
            idRegla);
    }

    /// <summary>
    /// Cambia la severidad de una regla (ERROR / WARNING / INFO).
    /// </summary>
    public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad)
    {
        return await EjecutarActualizacionAsync(
            "UPDATE ReglasValidacion SET Severidad = @Valor WHERE IdRegla = @IdRegla",
            new[] { ("@Valor", (object)severidad) },
            idRegla);
    }

    /// <summary>
    /// Cambia los parametros Parametro1 y Parametro2 de una regla.
    /// null o string vacio se guardan como NULL en la BD.
    /// </summary>
    public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2)
    {
        const string query = @"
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

        if (filas > 0)
        {
            _cache.Remove(CacheKey);
            _cache.Remove(CacheKeyValidador);
        }

        return filas > 0;
    }

    /// <summary>
    /// Helper interno para los UPDATEs de una sola columna sobre una regla.
    /// Invalida ambas caches si se modifico algun registro.
    /// </summary>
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

        if (filas > 0)
        {
            _cache.Remove(CacheKey);
            _cache.Remove(CacheKeyValidador);
        }

        return filas > 0;
    }
}
