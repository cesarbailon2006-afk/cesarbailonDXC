using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de consultas agregadas para las pantallas de Estadisticas:
    /// evolucion mensual, distribuciones por empresa, KPIs de guardias /
    /// intervenciones, etc. Solo lectura, sin cache (los resultados son
    /// muy dependientes del filtro de fechas y dificiles de invalidar).
    /// </summary>
    public class EstadisticasDAO
    {
        private readonly DbConnection _db;

        public EstadisticasDAO(DbConnection db)
        {
            _db = db;
        }

        /// <summary>
        /// Cuenta solicitudes mensuales de un empleado, filtrando por
        /// categoria de subtipo (ON_CALL, INTERVENCION, etc.) y rango de
        /// fechas. Devuelve un diccionario "yyyy-MM" -> total.
        /// </summary>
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
                  AND sv.Categoria = @categoria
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

        // Extrae la lista de comentarios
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
                  AND sv.Categoria = @categoria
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
        /// Obtiene el total de solicitudes validadas de una categoria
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
                  AND sv.Categoria = @categoria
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
        public async Task<decimal> ObtenerTotalHorasAsync(int idEmpleado, DateTime desde, DateTime hasta)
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
                  AND sv.Categoria != 'ON_CALL'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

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
                  AND sv.Categoria = @categoria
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
        /// Para cada guardia ON_CALL, cuenta las intervenciones del mismo trabajador
        /// que pertenecen a la misma empresa y cuya fecha cae dentro del rango real de la guardia.
        /// La empresa se detecta cruzando CommentsNotes con la tabla EmpresasValidas.
        /// Rangos reales:
        ///   - Guardia semanal (Codigo contiene WEEK sin WEEKEND): FechaInicio + 6 días.
        ///   - Guardia de fin de semana (Codigo contiene WEEKEND sin DAY WEEKEND): FechaInicio + 1 día.
        ///   - Guardia diaria: solo FechaInicio.
        /// </summary>
        public async Task<Dictionary<string, int>> ObtenerIntervencionesPorGuardiaAsync(
            int idEmpleado, DateTime desde, DateTime hasta)
        {
            var resultado = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT
                    CONVERT(VARCHAR(10), g.FechaInicioGuardia, 120) AS FechaGuardia,
                    COUNT(DISTINCT i.IdDetalle) AS NumIntervenciones
                FROM (
                    -- Guardias: rango real calculado según subtipo + empresa detectada
                    SELECT
                        CAST(d.FechaInicio AS DATE) AS FechaInicioGuardia,
                        MAX(CASE
                            WHEN sv.Codigo LIKE '%WEEK%' AND sv.Codigo NOT LIKE '%WEEKEND%'
                                THEN DATEADD(day, 6, CAST(d.FechaInicio AS DATE))
                            WHEN sv.Codigo LIKE '%WEEKEND%' AND sv.Codigo NOT LIKE '%DAY WEEKEND%'
                                THEN DATEADD(day, 1, CAST(d.FechaInicio AS DATE))
                            ELSE CAST(d.FechaInicio AS DATE)
                        END) AS FechaFinGuardia,
                        ev.NombreEmpresa
                    FROM Solicitudes s
                    INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                    INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                    INNER JOIN EmpresasValidas ev ON d.CommentsNotes LIKE '%' + ev.NombreEmpresa + '%'
                    WHERE s.IdEmpleado = @idEmpleado
                      AND d.FechaInicio >= @desde
                      AND d.FechaInicio <= @hasta
                      AND sv.Categoria = 'ON_CALL'
                      AND s.Validada = 1
                    GROUP BY CAST(d.FechaInicio AS DATE), ev.NombreEmpresa
                ) g
                LEFT JOIN (
                    -- Intervenciones con empresa detectada
                    SELECT
                        d.IdDetalle,
                        CAST(d.FechaInicio AS DATE) AS FechaInterv,
                        ev.NombreEmpresa
                    FROM Solicitudes s
                    INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                    INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                    INNER JOIN EmpresasValidas ev ON d.CommentsNotes LIKE '%' + ev.NombreEmpresa + '%'
                    WHERE s.IdEmpleado = @idEmpleado
                      AND d.FechaInicio >= @desde
                      AND d.FechaInicio <= @hasta
                      AND sv.Categoria != 'ON_CALL'
                      AND s.Validada = 1
                ) i ON i.FechaInterv BETWEEN g.FechaInicioGuardia AND g.FechaFinGuardia
                       AND i.NombreEmpresa = g.NombreEmpresa
                GROUP BY g.FechaInicioGuardia
                ORDER BY g.FechaInicioGuardia";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                resultado[reader.GetString(0)] = reader.GetInt32(1);

            return resultado;
        }

        /// <summary>
        /// Extrae comentarios de solicitudes que NO son guardias (Categoria != ON_CALL).
        /// Fuente unificada para detectar empresas en intervenciones.
        /// </summary>
        public async Task<List<string>> ObtenerComentariosNoGuardiasAsync(int idEmpleado, DateTime desde, DateTime hasta)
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
                  AND sv.Categoria != 'ON_CALL'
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
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado
                  AND d.FechaInicio >= @desde
                  AND d.FechaInicio <= @hasta
                  AND sv.Categoria != 'ON_CALL'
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
        /// Total de solicitudes validadas del trabajador que NO son guardias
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
                  AND sv.Categoria != 'ON_CALL'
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
                  AND sv.Categoria != 'ON_CALL'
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

        public async Task<List<EmpleadoVacacionesViewModel>> ObtenerEmpleadosConVacacionesAsync(string subtipoVacaciones)
        {
            var solicitudes = new List<Solicitud>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT
                    s.IdSolicitud,
                    s.IdEmpleado,
                    s.ManagerID,
                    s.RequestType,
                    s.IdSubtipo,
                    sv.Codigo AS CodigoSubtipo,
                    s.DateCreated,
                    s.DateFirstSubmitted,
                    s.DaysSinceFirstSubmission,
                    s.IdCurrentRequestStatus,
                    cre.Nombre AS CurrentRequestStatus,
                    s.CurrentRequestStatusDate,
                    s.CurrentRequestStatusDesc,
                    s.Validada,
                    e.NombreEmpleado,
                    e.EmployeeEmail,
                    e.CurrentEmployeePayrule,
                    e.CurrentEmployeeAccrualProfile,
                    m.ManagerName,
                    m.ManagerEmail,
                    d.IdDetalle,
                    d.FechaInicio,
                    d.FechaFin,
                    d.HoraInicio,
                    d.IdCodigoDePago,
                    cp.Codigo AS CodigoDePago,
                    d.AmountInHours,
                    d.CommentsNotes
                FROM Solicitudes s
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
                LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
                LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.Validada = 1
                  AND sv.Codigo = @subtipoVacaciones
                ORDER BY e.NombreEmpleado, d.FechaInicio DESC, s.IdSolicitud DESC";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@subtipoVacaciones", subtipoVacaciones);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                solicitudes.Add(MapearSolicitudVacaciones(reader));
            }

            return solicitudes
                .GroupBy(s => s.IdEmpleado)
                .Select(g => new EmpleadoVacacionesViewModel
                {
                    Empleado = g.First().Empleado,
                    Managers = g
                        .Select(s => s.Manager?.ManagerName ?? "")
                        .Where(m => !string.IsNullOrWhiteSpace(m))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(m => m)
                        .ToList(),
                    Solicitudes = g.ToList()
                })
                .OrderBy(e => e.Empleado.NombreEmpleado)
                .ToList();
        }

        public async Task<Dictionary<int, List<string>>> ObtenerManagersPorEmpleadoAsync()
        {
            var resultado = new Dictionary<int, List<string>>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT DISTINCT s.IdEmpleado, m.ManagerName
                FROM Solicitudes s
                INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                WHERE s.Validada = 1
                  AND m.ManagerName IS NOT NULL
                  AND LTRIM(RTRIM(m.ManagerName)) <> ''
                ORDER BY s.IdEmpleado, m.ManagerName";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var idEmpleado = reader.GetInt32(0);
                var manager = reader.GetString(1);

                if (!resultado.TryGetValue(idEmpleado, out var managers))
                {
                    managers = new List<string>();
                    resultado[idEmpleado] = managers;
                }

                managers.Add(manager);
            }

            return resultado;
        }

        public async Task<List<Solicitud>> ObtenerVacacionesEmpleadoAsync(
            int idEmpleado, DateTime? fechaDesde, DateTime? fechaHasta, string subtipoVacaciones)
        {
            var solicitudes = new List<Solicitud>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT
                    s.IdSolicitud,
                    s.IdEmpleado,
                    s.ManagerID,
                    s.RequestType,
                    s.IdSubtipo,
                    sv.Codigo AS CodigoSubtipo,
                    s.DateCreated,
                    s.DateFirstSubmitted,
                    s.DaysSinceFirstSubmission,
                    s.IdCurrentRequestStatus,
                    cre.Nombre AS CurrentRequestStatus,
                    s.CurrentRequestStatusDate,
                    s.CurrentRequestStatusDesc,
                    s.Validada,
                    e.NombreEmpleado,
                    e.EmployeeEmail,
                    e.CurrentEmployeePayrule,
                    e.CurrentEmployeeAccrualProfile,
                    m.ManagerName,
                    m.ManagerEmail,
                    d.IdDetalle,
                    d.FechaInicio,
                    d.FechaFin,
                    d.HoraInicio,
                    d.IdCodigoDePago,
                    cp.Codigo AS CodigoDePago,
                    d.AmountInHours,
                    d.CommentsNotes
                FROM Solicitudes s
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
                LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
                LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.Validada = 1
                  AND s.IdEmpleado = @idEmpleado
                  AND sv.Codigo = @subtipoVacaciones";

            using var cmd = new SqlCommand();
            cmd.Connection = conexion;
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@subtipoVacaciones", subtipoVacaciones);

            if (fechaDesde.HasValue)
            {
                sql += " AND d.FechaInicio >= @fechaDesde";
                cmd.Parameters.AddWithValue("@fechaDesde", fechaDesde.Value);
            }

            if (fechaHasta.HasValue)
            {
                sql += " AND d.FechaInicio <= @fechaHasta";
                cmd.Parameters.AddWithValue("@fechaHasta", fechaHasta.Value);
            }

            sql += " ORDER BY d.FechaInicio DESC, s.IdSolicitud DESC";
            cmd.CommandText = sql;

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                solicitudes.Add(MapearSolicitudVacaciones(reader));
            }

            return solicitudes;
        }

        private static Solicitud MapearSolicitudVacaciones(SqlDataReader reader)
        {
            var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
            var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
            var ordManagerID = reader.GetOrdinal("ManagerID");
            var ordRequestType = reader.GetOrdinal("RequestType");
            var ordIdSubtipo = reader.GetOrdinal("IdSubtipo");
            var ordCodigoSubtipo = reader.GetOrdinal("CodigoSubtipo");
            var ordDateCreated = reader.GetOrdinal("DateCreated");
            var ordDateFirstSubmitted = reader.GetOrdinal("DateFirstSubmitted");
            var ordDaysSinceFirstSubmission = reader.GetOrdinal("DaysSinceFirstSubmission");
            var ordIdCurrentRequestStatus = reader.GetOrdinal("IdCurrentRequestStatus");
            var ordCurrentRequestStatus = reader.GetOrdinal("CurrentRequestStatus");
            var ordCurrentRequestStatusDate = reader.GetOrdinal("CurrentRequestStatusDate");
            var ordCurrentRequestStatusDesc = reader.GetOrdinal("CurrentRequestStatusDesc");
            var ordValidada = reader.GetOrdinal("Validada");
            var ordNombreEmpleado = reader.GetOrdinal("NombreEmpleado");
            var ordEmployeeEmail = reader.GetOrdinal("EmployeeEmail");
            var ordCurrentEmployeePayrule = reader.GetOrdinal("CurrentEmployeePayrule");
            var ordCurrentEmployeeAccrualProfile = reader.GetOrdinal("CurrentEmployeeAccrualProfile");
            var ordManagerName = reader.GetOrdinal("ManagerName");
            var ordManagerEmail = reader.GetOrdinal("ManagerEmail");
            var ordIdDetalle = reader.GetOrdinal("IdDetalle");
            var ordFechaInicio = reader.GetOrdinal("FechaInicio");
            var ordFechaFin = reader.GetOrdinal("FechaFin");
            var ordHoraInicio = reader.GetOrdinal("HoraInicio");
            var ordIdCodigoDePago = reader.GetOrdinal("IdCodigoDePago");
            var ordCodigoDePago = reader.GetOrdinal("CodigoDePago");
            var ordAmountInHours = reader.GetOrdinal("AmountInHours");
            var ordCommentsNotes = reader.GetOrdinal("CommentsNotes");

            return new Solicitud
            {
                IdSolicitud = reader.GetInt32(ordIdSolicitud),
                IdEmpleado = reader.GetInt32(ordIdEmpleado),
                ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                RequestType = reader.IsDBNull(ordRequestType) ? null : reader.GetString(ordRequestType),
                IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                DateCreated = reader.IsDBNull(ordDateCreated) ? null : reader.GetDateTime(ordDateCreated),
                DateFirstSubmitted = reader.IsDBNull(ordDateFirstSubmitted) ? null : reader.GetDateTime(ordDateFirstSubmitted),
                DaysSinceFirstSubmission = reader.IsDBNull(ordDaysSinceFirstSubmission) ? 0 : reader.GetInt32(ordDaysSinceFirstSubmission),
                IdCurrentRequestStatus = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : reader.GetInt32(ordIdCurrentRequestStatus),
                CurrentRequestStatusDate = reader.IsDBNull(ordCurrentRequestStatusDate) ? null : reader.GetDateTime(ordCurrentRequestStatusDate),
                CurrentRequestStatusDesc = reader.IsDBNull(ordCurrentRequestStatusDesc) ? null : reader.GetString(ordCurrentRequestStatusDesc),
                Validada = !reader.IsDBNull(ordValidada) && reader.GetBoolean(ordValidada),
                Empleado = new Empleado
                {
                    IdEmpleado = reader.GetInt32(ordIdEmpleado),
                    NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? "" : reader.GetString(ordNombreEmpleado),
                    EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? "" : reader.GetString(ordEmployeeEmail),
                    CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? "" : reader.GetString(ordCurrentEmployeePayrule),
                    CurrentEmployeeAccrualProfile = reader.IsDBNull(ordCurrentEmployeeAccrualProfile) ? "" : reader.GetString(ordCurrentEmployeeAccrualProfile)
                },
                Manager = new Manager
                {
                    ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                    ManagerName = reader.IsDBNull(ordManagerName) ? "" : reader.GetString(ordManagerName),
                    ManagerEmail = reader.IsDBNull(ordManagerEmail) ? "" : reader.GetString(ordManagerEmail)
                },
                detalles = new DetalleSolicitud
                {
                    IdDetalle = reader.IsDBNull(ordIdDetalle) ? 0 : reader.GetInt32(ordIdDetalle),
                    IdSolicitud = reader.GetInt32(ordIdSolicitud),
                    FechaInicio = reader.IsDBNull(ordFechaInicio) ? null : reader.GetDateTime(ordFechaInicio),
                    FechaFin = reader.IsDBNull(ordFechaFin) ? null : reader.GetDateTime(ordFechaFin),
                    HoraInicio = reader.IsDBNull(ordHoraInicio) ? null : reader.GetTimeSpan(ordHoraInicio),
                    IdCodigoDePago = reader.IsDBNull(ordIdCodigoDePago) ? null : reader.GetInt32(ordIdCodigoDePago),
                    CodigoDePagoObj = reader.IsDBNull(ordIdCodigoDePago) ? null : new CodigoDePago
                    {
                        IdCodigoDePago = reader.GetInt32(ordIdCodigoDePago),
                        Codigo = reader.IsDBNull(ordCodigoDePago) ? "" : reader.GetString(ordCodigoDePago)
                    },
                    AmountInHours = reader.IsDBNull(ordAmountInHours) ? null : reader.GetDecimal(ordAmountInHours),
                    CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? "" : reader.GetString(ordCommentsNotes)
                },
                CurrentRequestStatusObj = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : new CurrentRequestStatus
                {
                    IdCurrentRequestStatus = reader.GetInt32(ordIdCurrentRequestStatus),
                    Nombre = reader.IsDBNull(ordCurrentRequestStatus) ? "" : reader.GetString(ordCurrentRequestStatus)
                },
                SubtipoObj = new SubtipoValido
                {
                    IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                    Codigo = reader.IsDBNull(ordCodigoSubtipo) ? "" : reader.GetString(ordCodigoSubtipo)
                }
            };
        }

        // =========================================================================
        // REGION: Estadísticas por Empresa
        // =========================================================================

        /// <summary>
        /// Total real de intervenciones (cualquier categoría != ON_CALL) que mencionan la empresa.
        /// Equivalente a la lógica usada en la tabla de empleados asignados.
        /// </summary>
        public async Task<int> ObtenerTotalIntervencionesEmpresaAsync(string empresa, DateTime desde, DateTime hasta)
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
                  AND sv.Categoria != 'ON_CALL'
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            return (int)await cmd.ExecuteScalarAsync();
        }

        /// <summary>
        /// Evolución mensual de intervenciones reales (cualquier categoría != ON_CALL) que mencionan la empresa.
        /// Equivalente a la lógica usada en la tabla de empleados asignados.
        /// </summary>
        public async Task<Dictionary<string, int>> ObtenerEvolucionMensualIntervencionesEmpresaAsync(string empresa, DateTime desde, DateTime hasta)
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
                  AND sv.Categoria != 'ON_CALL'
                  AND s.Validada = 1
                  AND d.CommentsNotes LIKE '%' + @empresa + '%'
                GROUP BY FORMAT(d.FechaInicio, 'yyyy-MM')
                ORDER BY FORMAT(d.FechaInicio, 'yyyy-MM')";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@empresa", empresa);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                resultados[reader.GetString(0)] = reader.GetInt32(1);

            return resultados;
        }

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
                  AND sv.Categoria = @categoria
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
                  AND sv.Categoria = @categoria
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
                    SUM(CASE WHEN sv.Categoria = 'ON_CALL' THEN 1 ELSE 0 END) AS Guardias,
                    SUM(CASE WHEN sv.Categoria != 'ON_CALL' THEN 1 ELSE 0 END) AS Intervenciones,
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
