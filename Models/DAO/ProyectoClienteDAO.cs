using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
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
        private const string CacheKeyAll = "proyectos_cliente_all";

        public ProyectoClienteDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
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

                const string sql = @"
                    SELECT IdProyecto, CodigoCompleto, IdPrefijo, NombreProyecto,
                           Activo, FechaAlta
                    FROM ProyectosCliente
                    ORDER BY CodigoCompleto;";
                using var cmd = new SqlCommand(sql, con);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    lista.Add(new ProyectoCliente
                    {
                        IdProyecto = reader.GetInt32(0),
                        CodigoCompleto = reader.GetString(1),
                        IdPrefijo = reader.GetInt32(2),
                        NombreProyecto = reader.IsDBNull(3) ? null : reader.GetString(3),
                        Activo = reader.GetBoolean(4),
                        FechaAlta = reader.GetDateTime(5)
                    });
                }
                return lista;
            }) ?? new List<ProyectoCliente>();
        }

        public async Task<ProyectoCliente?> ObtenerPorIdAsync(int id)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();

            const string sql = @"
                SELECT IdProyecto, CodigoCompleto, IdPrefijo, NombreProyecto,
                       Activo, FechaAlta
                FROM ProyectosCliente
                WHERE IdProyecto = @Id;";
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@Id", id);
            using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            return new ProyectoCliente
            {
                IdProyecto = reader.GetInt32(0),
                CodigoCompleto = reader.GetString(1),
                IdPrefijo = reader.GetInt32(2),
                NombreProyecto = reader.IsDBNull(3) ? null : reader.GetString(3),
                Activo = reader.GetBoolean(4),
                FechaAlta = reader.GetDateTime(5)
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
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            const string sql = @"
                INSERT INTO ProyectosCliente (CodigoCompleto, IdPrefijo, NombreProyecto)
                OUTPUT INSERTED.IdProyecto
                VALUES (@C, @P, @N);";
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@C", codigo.Trim());
            cmd.Parameters.AddWithValue("@P", idPrefijo);
            cmd.Parameters.AddWithValue("@N",
                (object?)(string.IsNullOrWhiteSpace(nombreProyecto) ? null : nombreProyecto.Trim())
                ?? DBNull.Value);
            var nuevoId = (int)(await cmd.ExecuteScalarAsync())!;
            _cache.Remove(CacheKeyAll);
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
            await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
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
            return nuevo is bool b ? b : Convert.ToBoolean(nuevo);
        }

        public async Task EliminarAsync(int idProyecto)
        {
            using var con = _db.GetConnection();
            await con.OpenAsync();
            using var cmd = new SqlCommand(
                "DELETE FROM ProyectosCliente WHERE IdProyecto = @Id", con);
            cmd.Parameters.AddWithValue("@Id", idProyecto);
            await cmd.ExecuteNonQueryAsync();
            _cache.Remove(CacheKeyAll);
        }
    }
}
