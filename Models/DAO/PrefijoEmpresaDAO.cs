using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de SOLO LECTURA para la tabla PrefijosEmpresa.
    ///
    /// Esta version es la version "plantilla": no expone CRUD desde la app
    /// porque el cross-check no esta activo todavia. La tabla se pre-popula
    /// con SQL\CreatePrefijosEmpresa.sql (seccion 1). Cuando se quiera
    /// permitir alta/baja desde UI, se anade aqui el equivalente a los
    /// metodos de ProyectoClienteDAO.
    ///
    /// Cache: 10 minutos. Se invalida en hot reload cuando se anada CRUD.
    /// </summary>
    public class PrefijoEmpresaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKeyAll = "prefijos_empresa_all";

        public PrefijoEmpresaDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        /// <summary>
        /// Devuelve todos los prefijos. Si la tabla aun no existe (entornos
        /// que no han corrido CreatePrefijosEmpresa.sql) devuelve lista vacia
        /// en vez de romper la UI.
        /// </summary>
        public async Task<List<PrefijoEmpresa>> ObtenerTodosAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyAll, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var lista = new List<PrefijoEmpresa>();

                using var con = _db.GetConnection();
                await con.OpenAsync();

                // Guarda: si la tabla no existe, devolvemos vacia silenciosamente.
                using (var check = new SqlCommand(
                    "SELECT 1 FROM sys.tables WHERE name = 'PrefijosEmpresa'", con))
                {
                    var exists = await check.ExecuteScalarAsync();
                    if (exists == null) return lista;
                }

                const string sql = @"
                    SELECT IdPrefijo, Prefijo, Pais, Empresa, Activo, FechaAlta
                    FROM PrefijosEmpresa
                    ORDER BY Empresa, Pais, Prefijo;";
                using var cmd = new SqlCommand(sql, con);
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
            }) ?? new List<PrefijoEmpresa>();
        }

        /// <summary>
        /// Agrupa los prefijos por nombre de empresa. Util para construir el
        /// arbol Empresa -> Prefijo -> Proyectos sin tener que recorrer la
        /// lista varias veces en la vista.
        /// </summary>
        public async Task<Dictionary<string, List<PrefijoEmpresa>>> ObtenerAgrupadosPorEmpresaAsync()
        {
            var todos = await ObtenerTodosAsync();
            return todos
                .Where(p => !string.IsNullOrWhiteSpace(p.Empresa))
                .GroupBy(p => p.Empresa, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderBy(p => p.Pais).ThenBy(p => p.Prefijo).ToList(),
                    StringComparer.OrdinalIgnoreCase);
        }

        public async Task<bool> ExistePrefijoPaisAsync(string prefijo, string pais)
        {
            if (string.IsNullOrWhiteSpace(prefijo) || string.IsNullOrWhiteSpace(pais)) return false;
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new SqlCommand(
                "SELECT 1 FROM PrefijosEmpresa WHERE Prefijo = @P AND Pais = @C", con);
            cmd.Parameters.AddWithValue("@P", prefijo.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@C", pais.Trim().ToUpperInvariant());
            return (await cmd.ExecuteScalarAsync()) != null;
        }

        public async Task<int> InsertarAsync(string prefijo, string pais, string empresa)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            const string sql = @"
                INSERT INTO PrefijosEmpresa (Prefijo, Pais, Empresa)
                OUTPUT INSERTED.IdPrefijo
                VALUES (@P, @C, @E);";
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@P", prefijo.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@C", pais.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@E", empresa.Trim());
            var id = (int)(await cmd.ExecuteScalarAsync())!;
            _cache.Remove(CacheKeyAll);
            return id;
        }

        public async Task EliminarAsync(int idPrefijo)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            // Si hay ProyectosCliente apuntando a este prefijo, la FK lo bloquea.
            // El controller debe avisar al usuario con un mensaje claro.
            using var cmd = new SqlCommand(
                "DELETE FROM PrefijosEmpresa WHERE IdPrefijo = @Id", con);
            cmd.Parameters.AddWithValue("@Id", idPrefijo);
            await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
        }
    }
}
