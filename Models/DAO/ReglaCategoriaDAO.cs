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
