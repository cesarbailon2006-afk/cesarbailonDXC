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
}
