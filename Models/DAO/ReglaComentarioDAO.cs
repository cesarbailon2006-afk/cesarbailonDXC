using MySqlConnector;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO para la tabla ReglasComentario (reglas que validan el contenido del
    /// campo CommentsNotes, p.ej. presencia obligatoria de codigo WBS o
    /// empresa). CRUD completo + reorder + invalidacion de cache compartido
    /// con <see cref="Services.Validador_solicitud"/> para que cambios en
    /// reglas se vean inmediatamente.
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
                entry.AddExpirationToken(_invalidator.RulesToken);
                var reglas = new List<ReglaComentario>();

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                var sql = @"SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad,
                                   Descripcion, TipoValidacion, Parametro1, Parametro2, Activa, Orden, categoria
                            FROM ReglasComentario WHERE Activa = 1 ORDER BY Orden";

                using var cmd = new MySqlCommand(sql, conexion);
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
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden, categoria
            FROM ReglasComentario
            ORDER BY Orden";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new MySqlCommand(query, connection);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
                reglas.Add(Mapear(reader));

            return reglas;
        }

        public async Task<ReglaComentario?> ObtenerPorIdAsync(int idRegla)
        {
            const string query = @"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden, categoria
            FROM ReglasComentario
            WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new MySqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Mapear(reader) : null;
        }

        public async Task<int> CrearAsync(ReglaComentario regla)
        {
            // MySQL: OUTPUT INSERTED.X -> SELECT LAST_INSERT_ID(); ISNULL -> IFNULL.
            const string sql = AuditContextMarker.SetSql + @"
            INSERT INTO ReglasComentario
                (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
                 Parametro1, Parametro2, Activa, Orden, categoria)
            VALUES
                (@Codigo, @Campo, @Tabla, @Severidad, @Descripcion, @TipoValidacion,
                 @Parametro1, @Parametro2, @Activa,
                 CASE WHEN @Orden = 0
                      THEN IFNULL((SELECT MAX(Orden) FROM (SELECT Orden FROM ReglasComentario) AS t), 0) + 1
                      ELSE @Orden END,
                 @categoria);
            SELECT LAST_INSERT_ID();";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Codigo", regla.Codigo ?? string.Empty);
            cmd.Parameters.AddWithValue("@Campo", regla.Campo ?? string.Empty);
            cmd.Parameters.AddWithValue("@Tabla", regla.Tabla ?? string.Empty);
            cmd.Parameters.AddWithValue("@Severidad", regla.Severidad ?? "WARNING");
            cmd.Parameters.AddWithValue("@Descripcion", regla.Descripcion ?? string.Empty);
            cmd.Parameters.AddWithValue("@TipoValidacion", regla.TipoValidacion ?? string.Empty);
            cmd.Parameters.AddWithValue("@Parametro1", string.IsNullOrWhiteSpace(regla.Parametro1) ? DBNull.Value : (object)regla.Parametro1);
            cmd.Parameters.AddWithValue("@Parametro2", string.IsNullOrWhiteSpace(regla.Parametro2) ? DBNull.Value : (object)regla.Parametro2);
            cmd.Parameters.AddWithValue("@Activa", regla.Activa);
            cmd.Parameters.AddWithValue("@Orden", regla.Orden);
            cmd.Parameters.AddWithValue("@categoria", string.IsNullOrWhiteSpace(regla.categoria) ? DBNull.Value : (object)regla.categoria);

            var idGenerado = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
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

            using var cmd = new MySqlCommand(sql, connection);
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
            using var cmd = new MySqlCommand(sql, connection);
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
            using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Severidad", severidad);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);
            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        public async Task<bool> ActualizarDescripcionAsync(int idRegla, string descripcion)
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Descripcion = @Descripcion WHERE IdReglaComentario = @IdRegla";
            using var connection = _db.GetConnection();
            await connection.OpenAsync();
            using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@Descripcion", descripcion);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);
            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2, string? categoria)
        {
            const string sql = AuditContextMarker.SetSql + @"
    UPDATE ReglasComentario
    SET Parametro1 = @P1,
        Parametro2 = @P2,
        Categoria = @Cat
    WHERE IdReglaComentario = @IdRegla";

            using var connection = _db.GetConnection();
            await connection.OpenAsync();

            using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@P1", string.IsNullOrWhiteSpace(parametro1) ? DBNull.Value : (object)parametro1);
            cmd.Parameters.AddWithValue("@P2", string.IsNullOrWhiteSpace(parametro2) ? DBNull.Value : (object)parametro2);
            cmd.Parameters.AddWithValue("@Cat", string.IsNullOrWhiteSpace(categoria) ? DBNull.Value : (object)categoria);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);

            var filas = await cmd.ExecuteNonQueryAsync();
            if (filas > 0) _invalidator.InvalidateAll();
            return filas > 0;
        }

        private static ReglaComentario Mapear(MySqlDataReader reader)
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
                Orden = reader.GetInt32(10),
                categoria = reader.IsDBNull(11) ? null : reader.GetString(11)
            };
        }
    }
}
