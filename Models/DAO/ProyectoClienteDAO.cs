using MySqlConnector;
using Microsoft.Extensions.Caching.Memory;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// Resultado de <see cref="ProyectoClienteDAO.ImportarDesdeHistoricoAsync"/>.
    /// </summary>
    public record ImportProyectosResultado(
        int Importados,
        int YaExisten,
        List<string> CodigosSinPrefijo);


    /// <summary>
    /// DAO de ProyectosCliente. Soporta lectura, alta/baja, edicion de nombre
    /// y toggle de Activo.
    ///
    /// Equivalencias SQL Server -> MySQL aplicadas:
    ///   sys.tables                       -> information_schema.tables
    ///   COL_LENGTH('dbo.X', 'col')       -> information_schema.columns
    ///   OUTPUT INSERTED.X (en INSERT)    -> INSERT + SELECT LAST_INSERT_ID()
    ///   OUTPUT INSERTED.X (en UPDATE)    -> UPDATE + SELECT separado
    ///   CAST(NULL AS NVARCHAR(200))      -> CAST(NULL AS CHAR)
    /// </summary>
    public class ProyectoClienteDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private readonly CacheInvalidator _invalidator;
        private const string CacheKeyAll = "proyectos_cliente_all";

        public ProyectoClienteDAO(DbConnection db, IMemoryCache cache, CacheInvalidator invalidator)
        {
            _db = db;
            _cache = cache;
            _invalidator = invalidator;
        }

        public async Task<List<ProyectoCliente>> ObtenerTodosAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyAll, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var lista = new List<ProyectoCliente>();

                using var con = _db.GetConnection();
                await con.OpenAsync();

                // Tabla puede no existir en entornos viejos.
                using (var check = new MySqlCommand(
                    "SELECT 1 FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'ProyectosCliente'", con))
                {
                    if (await check.ExecuteScalarAsync() == null) return lista;
                }

                var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);
                var campoIdEmpresa = tieneIdEmpresa ? "pc.IdEmpresa" : "CAST(NULL AS SIGNED) AS IdEmpresa";
                var campoNombreEmpresa = tieneIdEmpresa ? "ev.NombreEmpresa" : "CAST(NULL AS CHAR) AS NombreEmpresa";
                var joinEmpresa = tieneIdEmpresa ? "LEFT JOIN EmpresasValidas ev ON ev.IdEmpresa = pc.IdEmpresa" : string.Empty;
                var sql = $@"
                    SELECT pc.IdProyecto, pc.CodigoCompleto, pc.IdPrefijo, {campoIdEmpresa}, {campoNombreEmpresa},
                           pc.NombreProyecto, pc.Activo, pc.FechaAlta
                    FROM ProyectosCliente pc
                    {joinEmpresa}
                    ORDER BY pc.CodigoCompleto;";
                using var cmd = new MySqlCommand(sql, con);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    lista.Add(new ProyectoCliente
                    {
                        IdProyecto     = reader.GetInt32(0),
                        CodigoCompleto = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                        IdPrefijo      = reader.IsDBNull(2) ? null         : reader.GetInt32(2),
                        IdEmpresa      = reader.IsDBNull(3) ? null         : reader.GetInt32(3),
                        NombreEmpresa  = reader.IsDBNull(4) ? null         : reader.GetString(4),
                        NombreProyecto = reader.IsDBNull(5) ? null         : reader.GetString(5),
                        Activo         = !reader.IsDBNull(6) && reader.GetBoolean(6),
                        FechaAlta      = reader.IsDBNull(7) ? default      : reader.GetDateTime(7)
                    });
                }
                return lista;
            }) ?? new List<ProyectoCliente>();
        }

        public async Task<ProyectoCliente?> ObtenerPorIdAsync(int id)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();

            var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);
            var campoIdEmpresa = tieneIdEmpresa ? "pc.IdEmpresa" : "CAST(NULL AS SIGNED) AS IdEmpresa";
            var campoNombreEmpresa = tieneIdEmpresa ? "ev.NombreEmpresa" : "CAST(NULL AS CHAR) AS NombreEmpresa";
            var joinEmpresa = tieneIdEmpresa ? "LEFT JOIN EmpresasValidas ev ON ev.IdEmpresa = pc.IdEmpresa" : string.Empty;
            var sql = $@"
                SELECT pc.IdProyecto, pc.CodigoCompleto, pc.IdPrefijo, {campoIdEmpresa}, {campoNombreEmpresa},
                       pc.NombreProyecto, pc.Activo, pc.FechaAlta
                FROM ProyectosCliente pc
                {joinEmpresa}
                WHERE pc.IdProyecto = @Id;";
            using var cmd = new MySqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@Id", id);
            using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            return new ProyectoCliente
            {
                IdProyecto     = reader.GetInt32(0),
                CodigoCompleto = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                IdPrefijo      = reader.IsDBNull(2) ? null         : reader.GetInt32(2),
                IdEmpresa      = reader.IsDBNull(3) ? null         : reader.GetInt32(3),
                NombreEmpresa  = reader.IsDBNull(4) ? null         : reader.GetString(4),
                NombreProyecto = reader.IsDBNull(5) ? null         : reader.GetString(5),
                Activo         = !reader.IsDBNull(6) && reader.GetBoolean(6),
                FechaAlta      = reader.IsDBNull(7) ? default      : reader.GetDateTime(7)
            };
        }

        public async Task<bool> ExisteCodigoAsync(string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return false;
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new MySqlCommand(
                "SELECT 1 FROM ProyectosCliente WHERE CodigoCompleto = @C", con);
            cmd.Parameters.AddWithValue("@C", codigo.Trim());
            return (await cmd.ExecuteScalarAsync()) != null;
        }

        public async Task<int> InsertarAsync(string codigo, int idPrefijo, string? nombreProyecto)
            => await InsertarAsync(codigo, idPrefijo, null, nombreProyecto);

        public async Task<int> InsertarAsync(string codigo, int? idPrefijo, int? idEmpresa, string? nombreProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);
            // MySQL: INSERT seguido de SELECT LAST_INSERT_ID() (no hay OUTPUT INSERTED).
            var sql = tieneIdEmpresa
                ? @"
                INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, IdEmpresa, NombreProyecto)
                VALUES (@C, @P, @E, @N);
                SELECT LAST_INSERT_ID();"
                : @"
                INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, NombreProyecto)
                VALUES (@C, @P, @N);
                SELECT LAST_INSERT_ID();";
            using var cmd = new MySqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@C", codigo.Trim());
            cmd.Parameters.AddWithValue("@P", (object?)idPrefijo ?? DBNull.Value);
            if (tieneIdEmpresa)
                cmd.Parameters.AddWithValue("@E", (object?)idEmpresa ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@N",
                (object?)(string.IsNullOrWhiteSpace(nombreProyecto) ? null : nombreProyecto.Trim())
                ?? DBNull.Value);
            var nuevoId = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            _cache.Remove(CacheKeyAll);
            _invalidator.InvalidateAll();
            return nuevoId;
        }

        public async Task ActualizarNombreAsync(int idProyecto, string? nombreProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new MySqlCommand(
                "UPDATE ProyectosCliente SET NombreProyecto = @N WHERE IdProyecto = @Id", con);
            cmd.Parameters.AddWithValue("@N",
                (object?)(string.IsNullOrWhiteSpace(nombreProyecto) ? null : nombreProyecto.Trim())
                ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            var filas = await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
            if (filas > 0) _invalidator.InvalidateAll();
        }

        /// <summary>
        /// Alterna el flag Activo del proyecto. Devuelve el nuevo valor.
        /// MySQL no tiene OUTPUT INSERTED en UPDATE; hacemos UPDATE seguido de SELECT.
        /// </summary>
        public async Task<bool> ToggleActivoAsync(int idProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            const string sql = @"
                UPDATE ProyectosCliente
                SET Activo = CASE WHEN Activo = 1 THEN 0 ELSE 1 END
                WHERE IdProyecto = @Id;
                SELECT Activo FROM ProyectosCliente WHERE IdProyecto = @Id;";
            using var cmd = new MySqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            var nuevo = await cmd.ExecuteScalarAsync();
            _cache.Remove(CacheKeyAll);
            _invalidator.InvalidateAll();
            if (nuevo == null || nuevo == DBNull.Value) return false;
            return Convert.ToBoolean(nuevo);
        }

        public async Task EliminarAsync(int idProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new MySqlCommand(
                "DELETE FROM ProyectosCliente WHERE IdProyecto = @Id", con);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            var filas = await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
            if (filas > 0) _invalidator.InvalidateAll();
        }

        private static readonly Regex RxCodigoWbs = new(
            @"\b([A-Z]{2})(\d)-(\d)-?([A-Z]+)(\d*)((?:\.\d+){1,4})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public async Task<ImportProyectosResultado> ImportarDesdeHistoricoAsync(
            IEnumerable<string> comentarios,
            IEnumerable<PrefijoEmpresa> prefijos,
            IReadOnlyDictionary<string, int>? idsEmpresaPorNombre = null)
        {
            var lookup = new Dictionary<(string Alpha, string Pais), (int IdPrefijo, int? IdEmpresa)>();
            foreach (var p in prefijos)
            {
                var key = (
                    Alpha: (p.Prefijo ?? "").Trim().ToUpperInvariant(),
                    Pais:  (p.Pais    ?? "").Trim().ToUpperInvariant());
                if (!string.IsNullOrEmpty(key.Alpha) && !lookup.ContainsKey(key))
                {
                    int? idEmpresa = null;
                    if (!string.IsNullOrWhiteSpace(p.Empresa) &&
                        idsEmpresaPorNombre?.TryGetValue(p.Empresa.Trim(), out var id) == true)
                    {
                        idEmpresa = id;
                    }

                    lookup[key] = (p.IdPrefijo, idEmpresa);
                }
            }

            var candidatos = new Dictionary<string, (int IdPrefijo, int? IdEmpresa)>(StringComparer.OrdinalIgnoreCase);
            var sinPrefijo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var raw in comentarios)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                foreach (Match m in RxCodigoWbs.Matches(raw))
                {
                    var pais       = m.Groups[1].Value.ToUpperInvariant();
                    var paisDigit  = m.Groups[2].Value;
                    var rolDigit   = m.Groups[3].Value;
                    var alpha      = m.Groups[4].Value.ToUpperInvariant();
                    var projDigit  = m.Groups[5].Value;
                    var suffix     = m.Groups[6].Value;

                    var codigoNorm = $"{pais}{paisDigit}-{rolDigit}{alpha}{projDigit}{suffix}";

                    if (lookup.TryGetValue((alpha, pais), out var ids))
                    {
                        if (!candidatos.ContainsKey(codigoNorm))
                            candidatos[codigoNorm] = ids;
                    }
                    else
                    {
                        sinPrefijo.Add(codigoNorm);
                    }
                }
            }

            int importados = 0, yaExisten = 0;
            if (candidatos.Count > 0)
            {
                using var con = _db.GetConnection();
                await con.OpenAsync();
                var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);

                foreach (var (codigo, ids) in candidatos)
                {
                    using (var check = new MySqlCommand(
                        "SELECT 1 FROM ProyectosCliente WHERE CodigoCompleto = @C", con))
                    {
                        check.Parameters.AddWithValue("@C", codigo);
                        if (await check.ExecuteScalarAsync() != null) { yaExisten++; continue; }
                    }

                    var insertSql = tieneIdEmpresa
                        ? "INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, IdEmpresa) VALUES (@C, @P, @E);"
                        : "INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo) VALUES (@C, @P);";
                    using var ins = new MySqlCommand(insertSql, con);
                    ins.Parameters.AddWithValue("@C", codigo);
                    ins.Parameters.AddWithValue("@P", ids.IdPrefijo);
                    if (tieneIdEmpresa)
                        ins.Parameters.AddWithValue("@E", (object?)ids.IdEmpresa ?? DBNull.Value);
                    await ins.ExecuteNonQueryAsync();
                    importados++;
                }
            }

            if (importados > 0)
            {
                _cache.Remove(CacheKeyAll);
                _invalidator.InvalidateAll();
            }

            return new ImportProyectosResultado(
                importados,
                yaExisten,
                sinPrefijo.OrderBy(s => s).ToList());
        }

        /// <summary>
        /// Comprueba si la tabla ProyectosCliente tiene la columna IdEmpresa.
        /// MySQL equivalente: information_schema.columns.
        /// </summary>
        private static async Task<bool> TieneColumnaIdEmpresaAsync(MySqlConnection con)
        {
            using var cmd = new MySqlCommand(
                @"SELECT 1 FROM information_schema.columns
                  WHERE table_schema = DATABASE()
                    AND table_name = 'ProyectosCliente'
                    AND column_name = 'IdEmpresa'", con);
            var result = await cmd.ExecuteScalarAsync();
            return result != null && result != DBNull.Value;
        }
    }
}
