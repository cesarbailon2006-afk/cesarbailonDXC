using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// Resuelve la empresa a partir del prefijo de letras de un codigo WBS
    /// (ej. "BB" en ES1-8BB31.01.02 => BBVA). Es la capa determinista que
    /// complementa a la deteccion de empresa via IA.
    /// </summary>
    public class PrefijoEmpresaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "prefijos_empresa_mapa";

        public PrefijoEmpresaDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        /// <summary>
        /// Devuelve el mapa Prefijo -> Empresa, solo entradas activas.
        /// Usa comparador case-insensitive para que "bb", "BB" y "Bb" coincidan.
        /// </summary>
        public async Task<Dictionary<string, string>> ObtenerMapaAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                const string sql = "SELECT Prefijo, Empresa FROM dbo.PrefijosEmpresa WHERE Activo = 1";
                using var cmd = new SqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var prefijo = reader.GetString(0).Trim();
                    var empresa = reader.GetString(1).Trim();
                    if (!string.IsNullOrWhiteSpace(prefijo))
                        mapa[prefijo] = empresa;
                }

                return mapa;
            }) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
