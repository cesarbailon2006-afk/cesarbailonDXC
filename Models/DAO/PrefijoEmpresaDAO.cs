using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// Resuelve la empresa a partir del prefijo de letras de un codigo WBS y
    /// el pais (ES1-* o PT1-*). Es la capa determinista que complementa a la
    /// deteccion de empresa via IA. La clave natural es (Prefijo, Pais) para
    /// que el mismo prefijo pueda significar distinta empresa en cada pais.
    /// </summary>
    public class PrefijoEmpresaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "prefijos_empresa_mapa_v2";

        public PrefijoEmpresaDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        /// <summary>
        /// Devuelve el mapa (Prefijo, Pais) -> Empresa, solo entradas activas.
        /// Las claves se normalizan a mayusculas en memoria.
        /// </summary>
        public async Task<Dictionary<(string Prefijo, string Pais), string>> ObtenerMapaAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var mapa = new Dictionary<(string, string), string>();

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                const string sql = "SELECT Prefijo, Pais, Empresa FROM dbo.PrefijosEmpresa WHERE Activo = 1";
                using var cmd = new SqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var prefijo = reader.GetString(0).Trim().ToUpperInvariant();
                    var pais = reader.GetString(1).Trim().ToUpperInvariant();
                    var empresa = reader.GetString(2).Trim();
                    if (!string.IsNullOrWhiteSpace(prefijo) && !string.IsNullOrWhiteSpace(pais))
                        mapa[(prefijo, pais)] = empresa;
                }

                return mapa;
            }) ?? new Dictionary<(string, string), string>();
        }

        /// <summary>
        /// Devuelve todos los prefijos (activos e inactivos) para la vista de
        /// administracion. No se cachea.
        /// </summary>
        public async Task<List<PrefijoEmpresa>> ObtenerTodosAsync()
        {
            var lista = new List<PrefijoEmpresa>();

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            const string sql = @"
                SELECT IdPrefijo, Prefijo, Pais, Empresa, Activo, FechaAlta
                FROM dbo.PrefijosEmpresa
                ORDER BY Pais, Empresa, Prefijo";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new PrefijoEmpresa
                {
                    IdPrefijo = reader.GetInt32(0),
                    Prefijo = reader.GetString(1),
                    Pais = reader.GetString(2),
                    Empresa = reader.GetString(3),
                    Activo = reader.GetBoolean(4),
                    FechaAlta = reader.GetDateTime(5)
                });
            }

            return lista;
        }

        /// <summary>
        /// Inserta o reactiva un prefijo. Si ya existe con el mismo (Prefijo, Pais)
        /// actualiza la empresa y lo marca como activo. Invalida la cache.
        /// Devuelve true si se inserto o actualizo alguna fila.
        /// </summary>
        public async Task<bool> UpsertAsync(string prefijo, string pais, string empresa)
        {
            if (string.IsNullOrWhiteSpace(prefijo) || string.IsNullOrWhiteSpace(pais)
                || string.IsNullOrWhiteSpace(empresa))
                return false;

            const string sql = @"
                MERGE dbo.PrefijosEmpresa AS destino
                USING (SELECT @Prefijo AS Prefijo, @Pais AS Pais, @Empresa AS Empresa) AS origen
                    ON destino.Prefijo = origen.Prefijo AND destino.Pais = origen.Pais
                WHEN MATCHED THEN
                    UPDATE SET Empresa = origen.Empresa, Activo = 1
                WHEN NOT MATCHED THEN
                    INSERT (Prefijo, Pais, Empresa) VALUES (origen.Prefijo, origen.Pais, origen.Empresa);";

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@Prefijo", prefijo.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@Pais", pais.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@Empresa", empresa.Trim());

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0)
                _cache.Remove(CacheKey);
            return filas > 0;
        }

        /// <summary>
        /// Activa o desactiva un prefijo por IdPrefijo. Invalida la cache si
        /// la fila existia.
        /// </summary>
        public async Task<bool> ActualizarActivoAsync(int idPrefijo, bool activo)
        {
            const string sql = "UPDATE dbo.PrefijosEmpresa SET Activo = @Activo WHERE IdPrefijo = @Id";

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@Activo", activo);
            cmd.Parameters.AddWithValue("@Id", idPrefijo);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0)
                _cache.Remove(CacheKey);
            return filas > 0;
        }
    }
}
