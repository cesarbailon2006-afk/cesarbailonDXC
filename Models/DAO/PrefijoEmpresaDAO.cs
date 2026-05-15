using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de PrefijosEmpresa.
    ///
    /// Cache local: 10 minutos, invalidada en escrituras.
    /// Cache global (CacheInvalidator.RulesToken): se invalida tambien en
    /// escrituras para que el validador C# (que cachea prefijos junto a
    /// reglas/empresas) refresque inmediatamente al cambiar uno.
    /// </summary>
    public class PrefijoEmpresaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private readonly CacheInvalidator _invalidator;
        private const string CacheKeyAll = "prefijos_empresa_all";

        public PrefijoEmpresaDAO(DbConnection db, IMemoryCache cache, CacheInvalidator invalidator)
        {
            _db = db;
            _cache = cache;
            _invalidator = invalidator;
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
                    // Defensivo: aunque el schema marca NOT NULL para Prefijo/Pais/
                    // Empresa/Activo/FechaAlta, hemos visto filas en datos legacy
                    // (importados a mano antes de aplicar los DEFAULT en SQL) con
                    // FechaAlta o Activo a NULL. En vez de tumbar todo el arbol
                    // con SqlNullValueException, devolvemos defaults razonables.
                    lista.Add(new PrefijoEmpresa
                    {
                        IdPrefijo = reader.GetInt32(0),
                        Prefijo   = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                        Pais      = reader.IsDBNull(2) ? "ES"         : reader.GetString(2),
                        Empresa   = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                        Activo    = !reader.IsDBNull(4) && reader.GetBoolean(4),
                        FechaAlta = reader.IsDBNull(5) ? default      : reader.GetDateTime(5)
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
            _invalidator.InvalidateAll();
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
            var filas = await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
            if (filas > 0) _invalidator.InvalidateAll();
        }
    }
}
