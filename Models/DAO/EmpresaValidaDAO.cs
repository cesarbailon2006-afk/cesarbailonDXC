using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO para leer las empresas validas desde dbo.EmpresasValidas.
    /// Los resultados se cachean en memoria durante 10 minutos.
    /// </summary>
    public class EmpresaValidaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "empresas_validas";

        public EmpresaValidaDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        /// <summary>
        /// Obtiene todas las empresas válidas de la tabla dbo.EmpresasValidas.
        /// </summary>
        public async Task<List<string>> ObtenerTodasAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

                var empresas = new List<string>();

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                var sql = "SELECT NombreEmpresa FROM dbo.EmpresasValidas";
                using var cmd = new SqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var nombre = reader.GetString(0);
                    if (!string.IsNullOrWhiteSpace(nombre))
                        empresas.Add(nombre.Trim());
                }

                return empresas;
            }) ?? new List<string>();
        }

        /// <summary>
        /// Comprueba si el texto contiene al menos una empresa de la BD.
        /// Búsqueda case-insensitive por subcadena. Usa el cache interno.
        /// </summary>
        public async Task<string?> ObtenerEmpresaEncontradaAsync(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;

            var empresas = await ObtenerTodasAsync();
            return empresas.FirstOrDefault(e => texto.Contains(e, StringComparison.OrdinalIgnoreCase));
        }
    }
}
