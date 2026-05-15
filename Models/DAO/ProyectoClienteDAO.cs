using Microsoft.Data.SqlClient;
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
    /// y toggle de Activo. Pensado para la UI del arbol en Estadisticas >
    /// Por Cliente.
    ///
    /// Activo NO se usa todavia como gate de validacion (no hay evaluador
    /// CMT-009 activo). Se persiste para cuando se quiera activar el
    /// cross-check sin tener que volver a poblar la tabla.
    ///
    /// Cache: lista completa 10 min, invalidada en cualquier escritura.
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
                using (var check = new SqlCommand(
                    "SELECT 1 FROM sys.tables WHERE name = 'ProyectosCliente'", con))
                {
                    if (await check.ExecuteScalarAsync() == null) return lista;
                }

                var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);
                var campoIdEmpresa = tieneIdEmpresa ? "pc.IdEmpresa" : "CAST(NULL AS INT) AS IdEmpresa";
                var campoNombreEmpresa = tieneIdEmpresa ? "ev.NombreEmpresa" : "CAST(NULL AS NVARCHAR(200)) AS NombreEmpresa";
                var joinEmpresa = tieneIdEmpresa ? "LEFT JOIN dbo.EmpresasValidas ev ON ev.IdEmpresa = pc.IdEmpresa" : string.Empty;
                var sql = $@"
                    SELECT pc.IdProyecto, pc.CodigoCompleto, pc.IdPrefijo, {campoIdEmpresa}, {campoNombreEmpresa},
                           pc.NombreProyecto, pc.Activo, pc.FechaAlta
                    FROM ProyectosCliente pc
                    {joinEmpresa}
                    ORDER BY pc.CodigoCompleto;";
                using var cmd = new SqlCommand(sql, con);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    // Defensivo: aunque el schema marca NOT NULL para CodigoCompleto/
                    // Activo/FechaAlta, datos importados o restaurados de backup pueden
                    // tener NULL. Evitamos SqlNullValueException con defaults sanos.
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
            var campoIdEmpresa = tieneIdEmpresa ? "pc.IdEmpresa" : "CAST(NULL AS INT) AS IdEmpresa";
            var campoNombreEmpresa = tieneIdEmpresa ? "ev.NombreEmpresa" : "CAST(NULL AS NVARCHAR(200)) AS NombreEmpresa";
            var joinEmpresa = tieneIdEmpresa ? "LEFT JOIN dbo.EmpresasValidas ev ON ev.IdEmpresa = pc.IdEmpresa" : string.Empty;
            var sql = $@"
                SELECT pc.IdProyecto, pc.CodigoCompleto, pc.IdPrefijo, {campoIdEmpresa}, {campoNombreEmpresa},
                       pc.NombreProyecto, pc.Activo, pc.FechaAlta
                FROM ProyectosCliente pc
                {joinEmpresa}
                WHERE pc.IdProyecto = @Id;";
            using var cmd = new SqlCommand(sql, con);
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
            using var cmd = new SqlCommand(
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
            var sql = tieneIdEmpresa
                ? @"
                INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, IdEmpresa, NombreProyecto)
                OUTPUT INSERTED.IdProyecto
                VALUES (@C, @P, @E, @N);"
                : @"
                INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, NombreProyecto)
                OUTPUT INSERTED.IdProyecto
                VALUES (@C, @P, @N);";
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@C", codigo.Trim());
            cmd.Parameters.AddWithValue("@P", (object?)idPrefijo ?? DBNull.Value);
            if (tieneIdEmpresa)
                cmd.Parameters.AddWithValue("@E", (object?)idEmpresa ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@N",
                (object?)(string.IsNullOrWhiteSpace(nombreProyecto) ? null : nombreProyecto.Trim())
                ?? DBNull.Value);
            var nuevoId = (int)(await cmd.ExecuteScalarAsync())!;
            _cache.Remove(CacheKeyAll);
            _invalidator.InvalidateAll();
            return nuevoId;
        }

        public async Task ActualizarNombreAsync(int idProyecto, string? nombreProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new SqlCommand(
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
        /// </summary>
        public async Task<bool> ToggleActivoAsync(int idProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            const string sql = @"
                UPDATE ProyectosCliente
                SET Activo = CASE WHEN Activo = 1 THEN 0 ELSE 1 END
                OUTPUT INSERTED.Activo
                WHERE IdProyecto = @Id;";
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            var nuevo = await cmd.ExecuteScalarAsync();
            _cache.Remove(CacheKeyAll);
            _invalidator.InvalidateAll();
            return nuevo is bool b ? b : Convert.ToBoolean(nuevo);
        }

        public async Task EliminarAsync(int idProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new SqlCommand(
                "DELETE FROM ProyectosCliente WHERE IdProyecto = @Id", con);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            var filas = await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
            if (filas > 0) _invalidator.InvalidateAll();
        }

        // Regex de codigo WBS. Captura:
        //   1) pais letras  (ES / PT)        2) pais digit          (1)
        //   3) rol digit    (1/7/8...)       4) prefijo alfa        (MAP/AC/BB...)
        //   5) digito de proyecto opcional   (6/18/31...)
        //   6) sufijo dotted                 (.01.04 / .01.07.01)
        //
        // El "-?" tras el rol digit absorbe la errata vista en el corpus:
        // "ES1-1-MAP6.01.04" -> se normaliza a "ES1-1MAP6.01.04".
        private static readonly Regex RxCodigoWbs = new(
            @"\b([A-Z]{2})(\d)-(\d)-?([A-Z]+)(\d*)((?:\.\d+){1,4})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Escanea una lista de comentarios (los CommentsNotes de DetalleSolicitud
        /// para solicitudes validadas) y crea filas en ProyectosCliente para todos
        /// los codigos WBS detectados cuyo prefijo alfa exista en PrefijosEmpresa.
        ///
        /// Comportamiento:
        ///  - Codigos ya presentes se cuentan como YaExisten (no se sobreescribe).
        ///  - Codigos cuyo prefijo alfa no esta en PrefijosEmpresa se devuelven en
        ///    CodigosSinPrefijo (lista deduplicada) para que el admin decida si
        ///    anadirlos manualmente o seedear el prefijo.
        ///  - Normaliza la errata "ES1-1-MAP6..." -> "ES1-1MAP6...".
        ///  - NombreProyecto siempre se inserta como NULL: el texto que rodea al
        ///    codigo es muy variable y parsearlo daria mas falsos positivos que
        ///    valor. El admin lo rellena despues por la UI.
        ///
        /// NO usa transaccion: cada INSERT es independiente para que un fallo
        /// puntual (constraint, conexion) no haga rollback de los aciertos.
        /// </summary>
        public async Task<ImportProyectosResultado> ImportarDesdeHistoricoAsync(
            IEnumerable<string> comentarios,
            IEnumerable<PrefijoEmpresa> prefijos,
            IReadOnlyDictionary<string, int>? idsEmpresaPorNombre = null)
        {
            // Lookup (alpha+pais) -> IdPrefijo/IdEmpresa. Case-insensitive en ambas dimensiones.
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

            // Pasada 1: extraer codigos unicos y separar match-prefijo vs sin-prefijo.
            var candidatos = new Dictionary<string, (int IdPrefijo, int? IdEmpresa)>(StringComparer.OrdinalIgnoreCase); // codigoNorm -> ids
            var sinPrefijo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var raw in comentarios)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                foreach (Match m in RxCodigoWbs.Matches(raw))
                {
                    var pais       = m.Groups[1].Value.ToUpperInvariant(); // "ES"
                    var paisDigit  = m.Groups[2].Value;                     // "1"
                    var rolDigit   = m.Groups[3].Value;                     // "8"
                    var alpha      = m.Groups[4].Value.ToUpperInvariant(); // "MAP"
                    var projDigit  = m.Groups[5].Value;                     // "6" o ""
                    var suffix     = m.Groups[6].Value;                     // ".01.04"

                    // Reconstrucion normalizada (sin dash extra entre rolDigit y alpha).
                    var codigoNorm = $"{pais}{paisDigit}-{rolDigit}{alpha}{projDigit}{suffix}";

                    if (lookup.TryGetValue((alpha, pais), out var ids))
                    {
                        // Si aparece dos veces con prefijos distintos (improbable),
                        // se queda con el primero. Caso real no observado en el corpus.
                        if (!candidatos.ContainsKey(codigoNorm))
                            candidatos[codigoNorm] = ids;
                    }
                    else
                    {
                        sinPrefijo.Add(codigoNorm);
                    }
                }
            }

            // Pasada 2: insertar los nuevos.
            int importados = 0, yaExisten = 0;
            if (candidatos.Count > 0)
            {
                using var con = _db.GetConnection();
                await con.OpenAsync();
                var tieneIdEmpresa = await TieneColumnaIdEmpresaAsync(con);

                foreach (var (codigo, ids) in candidatos)
                {
                    using (var check = new SqlCommand(
                        "SELECT 1 FROM ProyectosCliente WHERE CodigoCompleto = @C", con))
                    {
                        check.Parameters.AddWithValue("@C", codigo);
                        if (await check.ExecuteScalarAsync() != null) { yaExisten++; continue; }
                    }

                    var insertSql = tieneIdEmpresa
                        ? "INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, IdEmpresa) VALUES (@C, @P, @E);"
                        : "INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo) VALUES (@C, @P);";
                    using var ins = new SqlCommand(insertSql, con);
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

        private static async Task<bool> TieneColumnaIdEmpresaAsync(SqlConnection con)
        {
            using var cmd = new SqlCommand(
                "SELECT COL_LENGTH('dbo.ProyectosCliente', 'IdEmpresa')", con);
            var result = await cmd.ExecuteScalarAsync();
            return result != null && result != DBNull.Value;
        }
    }
}
