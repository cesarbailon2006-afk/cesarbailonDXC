using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO para la tabla ReglasComentario. CRUD completo + reorder.
    ///
    /// Cada operacion de escritura prefija su SQL con
    /// <see cref="AuditContextMarker.SetSql"/> para que los triggers de
    /// auditoria reconozcan el origen "app" y no inserten una fila duplicada,
    /// y llama al <see cref="CacheInvalidator"/> para evictar las entradas
    /// CmtApi_* y la lista de reglas activas cacheadas por el validador.
    /// </summary>
    public class ReglaComentarioDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "reglas_comentario";
        private readonly ILogger<ReglaComentarioDAO> _logger;
        private readonly CacheInvalidator _invalidator;

        public ReglaComentarioDAO(DbConnection db, IMemoryCache cache, ILogger<ReglaComentarioDAO> logger, CacheInvalidator invalidator)
        {
            _db = db;
            _cache = cache;
            _logger = logger;
            _invalidator = invalidator;
        }

        public async Task<List<ReglaComentario>> ObtenerReglasActivasAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                // Cualquier write llama a InvalidateAll() y evicta esto en O(1).
                entry.AddExpirationToken(_invalidator.RulesToken);
                var reglas = new List<ReglaComentario>();

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                var sql = @"SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad,
                                   Descripcion, TipoValidacion, Parametro1, Parametro2, Activa, Orden
                            FROM ReglasComentario WHERE Activa = 1 ORDER BY Orden";

                using var cmd = new SqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                    reglas.Add(Mapear(reader));

                return reglas;
            }) ?? new List<ReglaComentario>();
        }

        public async Task<List<ReglaComentario>> ObtenerTodasAsync()
        {
            var reglas = new List<ReglaComentario>();

            const string query = @"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden
            FROM ReglasComentario
            ORDER BY Orden";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(query, connection);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
                reglas.Add(Mapear(reader));

            return reglas;
        }

        public async Task<ReglaComentario?> ObtenerPorIdAsync(int idRegla)
        {
            const string query = @"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden
            FROM ReglasComentario
            WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Mapear(reader) : null;
        }

        public async Task<int> CrearAsync(ReglaComentario regla)
        {
            const string sql = AuditContextMarker.SetSql + @"
            INSERT INTO ReglasComentario
                (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
                 Parametro1, Parametro2, Activa, Orden)
            OUTPUT INSERTED.IdReglaComentario
            VALUES
                (@Codigo, @Campo, @Tabla, @Severidad, @Descripcion, @TipoValidacion,
                 @Parametro1, @Parametro2, @Activa,
                 CASE WHEN @Orden = 0
                      THEN ISNULL((SELECT MAX(Orden) FROM ReglasComentario), 0) + 1
                      ELSE @Orden END);";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Codigo", regla.Codigo ?? string.Empty);
            cmd.Parameters.AddWithValue("@Campo", regla.Campo ?? string.Empty);
            cmd.Parameters.AddWithValue("@Tabla", regla.Tabla ?? string.Empty);
            cmd.Parameters.AddWithValue("@Severidad", regla.Severidad ?? "WARNING");
            cmd.Parameters.AddWithValue("@Descripcion", regla.Descripcion ?? string.Empty);
            cmd.Parameters.AddWithValue("@TipoValidacion", regla.TipoValidacion ?? string.Empty);
            cmd.Parameters.AddWithValue("@Parametro1",
                string.IsNullOrWhiteSpace(regla.Parametro1) ? DBNull.Value : (object)regla.Parametro1);
            cmd.Parameters.AddWithValue("@Parametro2",
                string.IsNullOrWhiteSpace(regla.Parametro2) ? DBNull.Value : (object)regla.Parametro2);
            cmd.Parameters.AddWithValue("@Activa", regla.Activa);
            cmd.Parameters.AddWithValue("@Orden", regla.Orden);

            var idGenerado = (int)(await cmd.ExecuteScalarAsync() ?? 0);
            if (idGenerado > 0) _invalidator.InvalidateAll();
            return idGenerado;
        }

        public async Task<ReglaComentario?> EliminarAsync(int idRegla)
        {
            var regla = await ObtenerPorIdAsync(idRegla);
            if (regla == null) return null;

            const string sql = AuditContextMarker.SetSql + "DELETE FROM ReglasComentario WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0 ? regla : null;
        }

        public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Activa = @Activa WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Activa", activa);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad)
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Severidad = @Severidad WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Severidad", severidad);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        /// <summary>
        /// Actualiza la descripcion de una regla de comentario. Tras el UPDATE,
        /// invalida los caches para que las siguientes validaciones de
        /// solicitudes muestren el texto nuevo en sus <c>ValidationError</c>.
        /// </summary>
        public async Task<bool> ActualizarDescripcionAsync(int idRegla, string descripcion)
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Descripcion = @Descripcion WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Descripcion", descripcion);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2)
        {
            const string sql = AuditContextMarker.SetSql + @"
            UPDATE ReglasComentario
            SET Parametro1 = @P1, Parametro2 = @P2
            WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@P1",
                string.IsNullOrWhiteSpace(parametro1) ? DBNull.Value : parametro1);
            cmd.Parameters.AddWithValue("@P2",
                string.IsNullOrWhiteSpace(parametro2) ? DBNull.Value : parametro2);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        public async Task<int> ActualizarOrdenBatchAsync(IDictionary<int, int> nuevosOrdenes)
        {
            if (nuevosOrdenes.Count == 0) return 0;

            using var connection = _db.GetConnection();
            await connection.OpenAsync();
            using var tx = (SqlTransaction)await connection.BeginTransactionAsync();

            var filas = 0;
            try
            {
                const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Orden = @Orden WHERE IdReglaComentario = @IdRegla";
                foreach (var (id, orden) in nuevosOrdenes)
                {
                    using var cmd = new SqlCommand(sql, connection, tx);
                    cmd.Parameters.AddWithValue("@Orden", orden);
                    cmd.Parameters.AddWithValue("@IdRegla", id);
                    filas += await cmd.ExecuteNonQueryAsync();
                }
                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Fallo en reorden batch de ReglasComentario ({Cantidad} filas); rollback aplicado",
                    nuevosOrdenes.Count);
                await tx.RollbackAsync();
                throw;
            }

            if (filas > 0) _invalidator.InvalidateAll();
            return filas;
        }

        private static ReglaComentario Mapear(SqlDataReader reader)
        {
            return new ReglaComentario
            {
                IdReglaComentario = reader.GetInt32(0),
                Codigo = reader.GetString(1),
                Campo = reader.GetString(2),
                Tabla = reader.GetString(3),
                Severidad = reader.GetString(4),
                Descripcion = reader.GetString(5),
                TipoValidacion = reader.GetString(6),
                Parametro1 = reader.IsDBNull(7) ? null : reader.GetString(7),
                Parametro2 = reader.IsDBNull(8) ? null : reader.GetString(8),
                Activa = reader.GetBoolean(9),
                Orden = reader.GetInt32(10)
            };
        }
    }
}
