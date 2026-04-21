using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class EstadisticasDAO
    {
        private readonly DbConnection _db;

        public EstadisticasDAO(DbConnection db)
        {
            _db = db;
        }

        public async Task<Dictionary<string, int>> ObtenerEvolucionMensualAsync(int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            var resultados = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT 
                    FORMAT(d.FechaInicio, 'yyyy-MM') AS Mes,
                    COUNT(*) AS Cantidad
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado 
                  AND d.FechaInicio >= @desde 
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1
                GROUP BY FORMAT(d.FechaInicio, 'yyyy-MM')
                ORDER BY FORMAT(d.FechaInicio, 'yyyy-MM')";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                resultados[reader.GetString(0)] = reader.GetInt32(1);
            }

            return resultados;
        }

        // Extrae la lista de comentarios para mandarlos a la IA
        public async Task<List<string>> ObtenerComentariosPorCategoriaAsync(int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            var comentarios = new List<string>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(d.CommentsNotes, '')
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado 
                  AND d.FechaInicio >= @desde 
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                comentarios.Add(reader.GetString(0));
            }

            return comentarios;
        }

        /// <summary>
        /// Obtiene el total de solicitudes validadas de una categoria para un trabajador.
        /// </summary>
        public async Task<int> ObtenerTotalPorCategoriaAsync(int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT COUNT(*)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            return (int)await cmd.ExecuteScalarAsync();
        }

        /// <summary>
        /// Obtiene la suma total de AmountInHours para solicitudes validadas del trabajador
        /// en el rango, filtrando opcionalmente por categoria. Si categoria es null, suma todas.
        /// </summary>
        public async Task<decimal> ObtenerTotalHorasAsync(int idEmpleado, DateTime desde, DateTime hasta, string? categoria = null)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(SUM(d.AmountInHours), 0)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND s.Validada = 1";

            if (!string.IsNullOrEmpty(categoria))
                sql += " AND sv.Codigo LIKE '%' + @categoria + '%'";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            if (!string.IsNullOrEmpty(categoria))
                cmd.Parameters.AddWithValue("@categoria", categoria);

            var result = await cmd.ExecuteScalarAsync();
            return result != DBNull.Value ? Convert.ToDecimal(result) : 0m;
        }

        /// <summary>
        /// Obtiene pares (comentario, AmountInHours) para poder asignar horas a empresas
        /// despues de detectar la empresa en el comentario.
        /// </summary>
        public async Task<List<(string Comentario, decimal Horas)>> ObtenerComentariosConHorasAsync(
            int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            var resultado = new List<(string, decimal)>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(d.CommentsNotes, ''), ISNULL(d.AmountInHours, 0)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                resultado.Add((reader.GetString(0), reader.GetDecimal(1)));
            }

            return resultado;
        }

        /// <summary>
        /// Obtiene las fechas de guardias con el conteo de intervenciones del mismo trabajador
        /// en esa misma fecha. Permite analizar cuantas intervenciones hubo por cada guardia.
        /// </summary>
        public async Task<Dictionary<string, int>> ObtenerIntervencionesPorGuardiaAsync(
            int idEmpleado, DateTime desde, DateTime hasta)
        {
            var resultado = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT 
                    CONVERT(VARCHAR(10), g.FechaGuardia, 120) AS FechaGuardia,
                    ISNULL(i.NumIntervenciones, 0) AS NumIntervenciones
                FROM (
                    SELECT DISTINCT CAST(d.FechaInicio AS DATE) AS FechaGuardia
                    FROM Solicitudes s
                    INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                    INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                    WHERE s.IdEmpleado = @idEmpleado
                      AND d.FechaInicio >= @desde
                      AND d.FechaInicio <= @hasta
                      AND sv.Codigo LIKE '%ON CALL%'
                      AND s.Validada = 1
                ) g
                LEFT JOIN (
                    SELECT CAST(d.FechaInicio AS DATE) AS FechaInterv, COUNT(*) AS NumIntervenciones
                    FROM Solicitudes s
                    INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                    INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                    WHERE s.IdEmpleado = @idEmpleado
                      AND d.FechaInicio >= @desde
                      AND d.FechaInicio <= @hasta
                      AND sv.Codigo LIKE '%INTERV%'
                      AND s.Validada = 1
                    GROUP BY CAST(d.FechaInicio AS DATE)
                ) i ON g.FechaGuardia = i.FechaInterv
                ORDER BY g.FechaGuardia";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                resultado[reader.GetString(0)] = reader.GetInt32(1);
            }

            return resultado;
        }

        /// <summary>
        /// Extrae todos los comentarios de solicitudes validadas del trabajador, sin filtrar por categoría.
        /// Usado para detectar empresas en CUALQUIER tipo de solicitud.
        /// </summary>
        public async Task<List<string>> ObtenerTodosComentariosAsync(int idEmpleado, DateTime desde, DateTime hasta)
        {
            var comentarios = new List<string>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(d.CommentsNotes, '')
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                comentarios.Add(reader.GetString(0));

            return comentarios;
        }

        /// <summary>
        /// Extrae todos los pares (comentario, horas) de solicitudes validadas, sin filtrar por categoría.
        /// </summary>
        public async Task<List<(string Comentario, decimal Horas)>> ObtenerTodosComentariosConHorasAsync(
            int idEmpleado, DateTime desde, DateTime hasta)
        {
            var resultado = new List<(string, decimal)>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(d.CommentsNotes, ''), ISNULL(d.AmountInHours, 0)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                resultado.Add((reader.GetString(0), reader.GetDecimal(1)));

            return resultado;
        }

        /// <summary>
        /// Total de solicitudes validadas del trabajador que NO son guardias (no contienen ON CALL).
        /// Representa el total real de intervenciones/trabajos realizados.
        /// </summary>
        public async Task<int> ObtenerTotalNoGuardiasAsync(int idEmpleado, DateTime desde, DateTime hasta)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT COUNT(*)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo NOT LIKE '%ON CALL%'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            return (int)await cmd.ExecuteScalarAsync();
        }

        /// <summary>
        /// Evolución mensual de todas las solicitudes validadas que NO son guardias.
        /// </summary>
        public async Task<Dictionary<string, int>> ObtenerEvolucionMensualNoGuardiasAsync(
            int idEmpleado, DateTime desde, DateTime hasta)
        {
            var resultados = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT FORMAT(d.FechaInicio, 'yyyy-MM') AS Mes, COUNT(*) AS Cantidad
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo NOT LIKE '%ON CALL%'
                  AND s.Validada = 1
                GROUP BY FORMAT(d.FechaInicio, 'yyyy-MM')
                ORDER BY FORMAT(d.FechaInicio, 'yyyy-MM')";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                resultados[reader.GetString(0)] = reader.GetInt32(1);

            return resultados;
        }

        // =========================================================================
        // REGION: Estadísticas por Empresa
        // =========================================================================

        /// <summary>
        /// Total de solicitudes validadas de una categoría cuyo comentario contiene el nombre de empresa.
        /// </summary>
        public async Task<int> ObtenerTotalPorEmpresaYCategoriaAsync(string empresa, DateTime desde, DateTime hasta, string categoria)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT COUNT(*)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            return (int)await cmd.ExecuteScalarAsync();
        }

        public async Task<decimal> ObtenerTotalHorasEmpresaAsync(string empresa, DateTime desde, DateTime hasta)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(SUM(d.AmountInHours), 0)
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            var result = await cmd.ExecuteScalarAsync();
            return result != DBNull.Value ? Convert.ToDecimal(result) : 0m;
        }

        public async Task<Dictionary<string, int>> ObtenerEvolucionMensualEmpresaAsync(string empresa, DateTime desde, DateTime hasta, string categoria)
        {
            var resultados = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT FORMAT(d.FechaInicio, 'yyyy-MM') AS Mes, COUNT(*) AS Cantidad
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Codigo LIKE '%' + @categoria + '%'
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'
                GROUP BY FORMAT(d.FechaInicio, 'yyyy-MM')
                ORDER BY FORMAT(d.FechaInicio, 'yyyy-MM')";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                resultados[reader.GetString(0)] = reader.GetInt32(1);
            }
            return resultados;
        }

        /// <summary>
        /// Trabajadores distintos que tienen solicitudes validadas mencionando la empresa.
        /// </summary>
        public async Task<List<(int IdEmpleado, string Nombre, int Guardias, int Intervenciones, decimal Horas)>> ObtenerTrabajadoresPorEmpresaAsync(
            string empresa, DateTime desde, DateTime hasta)
        {
            var resultado = new List<(int, string, int, decimal)>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT 
                    e.IdEmpleado,
                    e.NombreEmpleado,
                    SUM(CASE WHEN sv.Codigo LIKE '%ON CALL%' THEN 1 ELSE 0 END) AS Guardias,
                    SUM(CASE WHEN sv.Codigo LIKE '%INTERV%' THEN 1 ELSE 0 END) AS Intervenciones,
                    ISNULL(SUM(d.AmountInHours), 0) AS Horas
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                WHERE d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'
                GROUP BY e.IdEmpleado, e.NombreEmpleado
                ORDER BY e.NombreEmpleado";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            var lista = new List<(int IdEmpleado, string Nombre, int Guardias, int Intervenciones, decimal Horas)>();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add((reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetDecimal(4)));
            }
            return lista;
        }
    }
}