using MySqlConnector;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla Solicitudes (cabecera) + orquestador de la insercion
    /// con sus detalles.
    ///
    /// MIGRACION SQL SERVER -> MySQL:
    /// El SqlBulkCopy + tabla #temp + OUTPUT INSERTED original se reemplaza
    /// por INSERT IGNORE + control de IDs en C#. Para los volumenes tipicos
    /// de import desde Excel (cientos / pocos miles de filas) el rendimiento
    /// es suficiente y se evita la complejidad de MySqlBulkCopy (que requiere
    /// LOAD DATA INFILE + permisos especiales en el servidor).
    /// </summary>
    public class SolicitudDAO
    {
        private readonly DbConnection _db;
        private readonly DetalleSolicitudDAO _detalleDAO;

        public SolicitudDAO(DbConnection db, DetalleSolicitudDAO detalleDAO)
        {
            _db = db;
            _detalleDAO = detalleDAO;
        }

        // =====================================================================
        // INSERCION MASIVA
        // =====================================================================

        public async Task InsertarListaAsync(List<Solicitud> solicitudes)
        {
            if (solicitudes.Count == 0) return;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var transaccion = (MySqlTransaction)await conexion.BeginTransactionAsync();

            try
            {
                await InsertarListaAsync(solicitudes, conexion, transaccion);
                await transaccion.CommitAsync();
            }
            catch
            {
                await transaccion.RollbackAsync();
                throw;
            }
        }

        public async Task InsertarListaAsync(List<Solicitud> solicitudes, MySqlConnection conexion, MySqlTransaction transaccion)
        {
            if (solicitudes.Count == 0) return;

            // Resolver IdCodigoDePago desde CodigoDePagoObj
            foreach (var s in solicitudes)
            {
                if (s.detalles != null && s.detalles.CodigoDePagoObj != null && s.detalles.CodigoDePagoObj.IdCodigoDePago > 0)
                {
                    s.detalles.IdCodigoDePago = s.detalles.CodigoDePagoObj.IdCodigoDePago;
                }
            }

            // 1. Saber que IdSolicitud ya existen para no insertar detalles de los duplicados.
            var inputIds = solicitudes.Select(s => s.IdSolicitud).Distinct().ToList();
            var existingIds = new HashSet<int>();
            if (inputIds.Count > 0)
            {
                var inClause = string.Join(",", inputIds.Select((_, i) => $"@id{i}"));
                var checkSql = $"SELECT IdSolicitud FROM Solicitudes WHERE IdSolicitud IN ({inClause})";
                using var checkCmd = new MySqlCommand(checkSql, conexion, transaccion);
                for (int i = 0; i < inputIds.Count; i++)
                    checkCmd.Parameters.AddWithValue($"@id{i}", inputIds[i]);
                using var reader = await checkCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    existingIds.Add(reader.GetInt32(0));
            }

            // 2. INSERT IGNORE de las solicitudes (los duplicados de PK se ignoran silenciosamente).
            const string sqlInsertSol = @"
                INSERT IGNORE INTO Solicitudes
                    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo, DateCreated,
                     DateFirstSubmitted, DaysSinceFirstSubmission, IdCurrentRequestStatus,
                     CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
                VALUES
                    (@IdSolicitud, @IdEmpleado, @ManagerID, @RequestType, @IdSubtipo, @DateCreated,
                     @DateFirstSubmitted, @DaysSinceFirstSubmission, @IdCurrentRequestStatus,
                     @CurrentRequestStatusDate, @CurrentRequestStatusDesc, @Validada)";

            foreach (var s in solicitudes)
            {
                if (existingIds.Contains(s.IdSolicitud)) continue;

                object idStatus;
                if (s.CurrentRequestStatusObj != null && s.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                    idStatus = s.CurrentRequestStatusObj.IdCurrentRequestStatus;
                else if (s.IdCurrentRequestStatus.HasValue)
                    idStatus = s.IdCurrentRequestStatus.Value;
                else
                    idStatus = DBNull.Value;

                using var cmd = new MySqlCommand(sqlInsertSol, conexion, transaccion);
                cmd.Parameters.AddWithValue("@IdSolicitud", s.IdSolicitud);
                cmd.Parameters.AddWithValue("@IdEmpleado", s.IdEmpleado);
                cmd.Parameters.AddWithValue("@ManagerID", s.ManagerID);
                cmd.Parameters.AddWithValue("@RequestType", (object?)s.RequestType ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@IdSubtipo", s.SubtipoObj?.IdSubtipo ?? 0);
                cmd.Parameters.AddWithValue("@DateCreated", (object?)s.DateCreated ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@DateFirstSubmitted", (object?)s.DateFirstSubmitted ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@DaysSinceFirstSubmission", s.DaysSinceFirstSubmission);
                cmd.Parameters.AddWithValue("@IdCurrentRequestStatus", idStatus);
                cmd.Parameters.AddWithValue("@CurrentRequestStatusDate", (object?)s.CurrentRequestStatusDate ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CurrentRequestStatusDesc", (object?)s.CurrentRequestStatusDesc ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Validada", s.Validada);
                await cmd.ExecuteNonQueryAsync();
            }

            // 3. Insertar detalles solo de las solicitudes que no existian antes.
            const string sqlInsertDet = @"
                INSERT INTO DetalleSolicitud
                    (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago, AmountInHours,
                     SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours,
                     OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
                VALUES
                    (@IdSolicitud, @FechaInicio, @FechaFin, @HoraInicio, @IdCodigoDePago, @AmountInHours,
                     @SymbolicSourceType, @SymbolicAmountType, @UnavailableAmountHours,
                     @OverrideShift, @CreateOpenShift, @AutomaticApproval, @CommentsNotes)";

            foreach (var s in solicitudes)
            {
                if (existingIds.Contains(s.IdSolicitud)) continue;
                if (s.detalles == null) continue;
                var d = s.detalles;

                using var cmd = new MySqlCommand(sqlInsertDet, conexion, transaccion);
                cmd.Parameters.AddWithValue("@IdSolicitud", s.IdSolicitud);
                cmd.Parameters.AddWithValue("@FechaInicio", (object?)d.FechaInicio ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@FechaFin", (object?)d.FechaFin ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@HoraInicio", (object?)d.HoraInicio ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@IdCodigoDePago",
                    d.IdCodigoDePago.HasValue && d.IdCodigoDePago > 0 ? d.IdCodigoDePago.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@AmountInHours", d.AmountInHours);
                cmd.Parameters.AddWithValue("@SymbolicSourceType", (object?)d.SymbolicSourceType ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SymbolicAmountType", (object?)d.SymbolicAmountType ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@UnavailableAmountHours", d.UnavailableAmountHours);
                cmd.Parameters.AddWithValue("@OverrideShift", d.OverrideShift);
                cmd.Parameters.AddWithValue("@CreateOpenShift", d.CreateOpenShift);
                cmd.Parameters.AddWithValue("@AutomaticApproval", d.AutomaticApproval);
                cmd.Parameters.AddWithValue("@CommentsNotes", (object?)d.CommentsNotes ?? DBNull.Value);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        // =====================================================================
        // CONSULTAS
        // =====================================================================

        public async Task<List<Solicitud>> ObtenerTodasAsync()
        {
            var solicitudes = new List<Solicitud>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT
            s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType,
            s.IdSubtipo, sv.Codigo as CodigoSubtipo,
            s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission,
            s.IdCurrentRequestStatus, cre.Nombre as CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
            e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
            m.ManagerName, m.ManagerEmail,
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.HoraInicio, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.Validada = 0";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                solicitudes.Add(MapearSolicitud(reader));
            }
            return solicitudes;
        }

        public async Task ValidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "UPDATE Solicitudes SET Validada = 1 WHERE IdSolicitud = @id";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarEstadoAsync(int idSolicitud, string nombreEstado)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = @"UPDATE Solicitudes
                        SET IdCurrentRequestStatus = (
                            SELECT IdCurrentRequestStatus FROM CurrentRequestStatus WHERE Nombre = @nombre
                        )
                        WHERE IdSolicitud = @id";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            cmd.Parameters.AddWithValue("@nombre", nombreEstado);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DesvalidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "UPDATE Solicitudes SET Validada = 0 WHERE IdSolicitud = @id";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Solicitud?> ObtenerPorIdAsync(int id)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT
            s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType,
            s.IdSubtipo, sv.Codigo as CodigoSubtipo,
            s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission,
            s.IdCurrentRequestStatus, cre.Nombre as CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
            e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
            m.ManagerName, m.ManagerEmail,
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.HoraInicio, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.IdSolicitud = @id";

            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", id);
            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapearSolicitud(reader);
            }
            return null;
        }

        // =====================================================================
        // ACTUALIZACION
        // =====================================================================

        public async Task ActualizarAsync(Solicitud solicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlSol = @"UPDATE Solicitudes
                   SET IdSubtipo = @idSubtipo,
                       DateCreated = @dCre,
                       DateFirstSubmitted = @dSub,
                       IdCurrentRequestStatus = @idStatus,
                       CurrentRequestStatusDate = @statusDate
                   WHERE IdSolicitud = @id";

            using var cmd1 = new MySqlCommand(sqlSol, conexion);
            cmd1.Parameters.AddWithValue("@id", solicitud.IdSolicitud);

            if (solicitud.IdSubtipo > 0)
                cmd1.Parameters.AddWithValue("@idSubtipo", solicitud.IdSubtipo);
            else if (solicitud.SubtipoObj != null && solicitud.SubtipoObj.IdSubtipo > 0)
                cmd1.Parameters.AddWithValue("@idSubtipo", solicitud.SubtipoObj.IdSubtipo);
            else
                cmd1.Parameters.AddWithValue("@idSubtipo", DBNull.Value);

            cmd1.Parameters.AddWithValue("@dCre", solicitud.DateCreated ?? (object)DBNull.Value);
            cmd1.Parameters.AddWithValue("@dSub", solicitud.DateFirstSubmitted ?? (object)DBNull.Value);

            if (solicitud.IdCurrentRequestStatus.HasValue)
                cmd1.Parameters.AddWithValue("@idStatus", solicitud.IdCurrentRequestStatus.Value);
            else if (solicitud.CurrentRequestStatusObj != null && solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                cmd1.Parameters.AddWithValue("@idStatus", solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus);
            else
                cmd1.Parameters.AddWithValue("@idStatus", DBNull.Value);

            cmd1.Parameters.AddWithValue("@statusDate", solicitud.CurrentRequestStatusDate ?? (object)DBNull.Value);
            await cmd1.ExecuteNonQueryAsync();

            if (solicitud.Empleado != null)
            {
                var sqlEmp = @"UPDATE Empleados SET NombreEmpleado = @nom, EmployeeEmail = @email, CurrentEmployeePayrule = @pay WHERE IdEmpleado = @idEmp";
                using var cmd2 = new MySqlCommand(sqlEmp, conexion);
                cmd2.Parameters.AddWithValue("@idEmp", solicitud.IdEmpleado);
                cmd2.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Empleado.NombreEmpleado) ? (object)DBNull.Value : solicitud.Empleado.NombreEmpleado);
                cmd2.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Empleado.EmployeeEmail) ? (object)DBNull.Value : solicitud.Empleado.EmployeeEmail);
                cmd2.Parameters.AddWithValue("@pay", string.IsNullOrEmpty(solicitud.Empleado.CurrentEmployeePayrule) ? (object)DBNull.Value : solicitud.Empleado.CurrentEmployeePayrule);
                await cmd2.ExecuteNonQueryAsync();
            }

            if (solicitud.Manager != null)
            {
                var sqlMan = @"UPDATE Managers SET ManagerName = @nom, ManagerEmail = @email WHERE ManagerID = @idMan";
                using var cmd3 = new MySqlCommand(sqlMan, conexion);
                cmd3.Parameters.AddWithValue("@idMan", solicitud.ManagerID);
                cmd3.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Manager.ManagerName) ? (object)DBNull.Value : solicitud.Manager.ManagerName);
                cmd3.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Manager.ManagerEmail) ? (object)DBNull.Value : solicitud.Manager.ManagerEmail);
                await cmd3.ExecuteNonQueryAsync();
            }

            if (solicitud.detalles != null)
            {
                var sqlDet = @"UPDATE DetalleSolicitud SET FechaInicio = @fIni, FechaFin = @fFin, HoraInicio = @hIni, IdCodigoDePago = @idCod, AmountInHours = @horas, CommentsNotes = @comentarios WHERE IdSolicitud = @idSol";
                using var cmd4 = new MySqlCommand(sqlDet, conexion);
                cmd4.Parameters.AddWithValue("@idSol", solicitud.IdSolicitud);
                cmd4.Parameters.AddWithValue("@fIni", solicitud.detalles.FechaInicio ?? (object)DBNull.Value);
                cmd4.Parameters.AddWithValue("@fFin", solicitud.detalles.FechaFin ?? (object)DBNull.Value);
                cmd4.Parameters.AddWithValue("@hIni", solicitud.detalles.HoraInicio ?? (object)DBNull.Value);

                if (solicitud.detalles.IdCodigoDePago.HasValue)
                    cmd4.Parameters.AddWithValue("@idCod", solicitud.detalles.IdCodigoDePago.Value);
                else if (solicitud.detalles.CodigoDePagoObj != null && solicitud.detalles.CodigoDePagoObj.IdCodigoDePago > 0)
                    cmd4.Parameters.AddWithValue("@idCod", solicitud.detalles.CodigoDePagoObj.IdCodigoDePago);
                else
                    cmd4.Parameters.AddWithValue("@idCod", DBNull.Value);

                cmd4.Parameters.AddWithValue("@horas", solicitud.detalles.AmountInHours);
                cmd4.Parameters.AddWithValue("@comentarios", string.IsNullOrEmpty(solicitud.detalles.CommentsNotes) ? (object)DBNull.Value : solicitud.detalles.CommentsNotes);
                await cmd4.ExecuteNonQueryAsync();
            }
        }

        // =====================================================================
        // ELIMINACION
        // =====================================================================

        public async Task EliminarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlDetalle = "DELETE FROM DetalleSolicitud WHERE IdSolicitud = @id";
            using var cmdDetalle = new MySqlCommand(sqlDetalle, conexion);
            cmdDetalle.Parameters.AddWithValue("@id", idSolicitud);
            await cmdDetalle.ExecuteNonQueryAsync();

            var sqlSolicitud = "DELETE FROM Solicitudes WHERE IdSolicitud = @id";
            using var cmdSolicitud = new MySqlCommand(sqlSolicitud, conexion);
            cmdSolicitud.Parameters.AddWithValue("@id", idSolicitud);
            await cmdSolicitud.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Inserta una fila en solicitudesauditoria para que aparezca en la
        /// pantalla "Registro de Solicitudes" y para alimentar la capa 3 del IA.
        /// Se invoca desde validaciones masivas y descargas de erroneas.
        ///
        /// El JSON de antes/despues se rellenara cuando enchufemos el editor
        /// de detalles; ahora dejamos NULL y solo registramos la accion.
        /// </summary>
        public async Task RegistrarEnAuditoriaAsync(
            int idSolicitud,
            string accion,
            string? campo = null,
            string? razon = null,
            string? valoresAntes = null,
            string? valoresDespues = null)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Necesitamos ManagerID/ManagerName aunque sea solo para auditoria.
            // Si la solicitud ya fue eliminada (caso descarga -> eliminar), no
            // bloqueamos por ello: usamos un placeholder.
            int managerId = 0;
            string managerName = "(desconocido)";
            using (var cmdMgr = new MySqlCommand(
                @"SELECT m.ManagerID, m.ManagerName
                  FROM Solicitudes s
                  INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                  WHERE s.IdSolicitud = @id LIMIT 1", conexion))
            {
                cmdMgr.Parameters.AddWithValue("@id", idSolicitud);
                using var rd = await cmdMgr.ExecuteReaderAsync();
                if (await rd.ReadAsync())
                {
                    managerId = rd.GetInt32(0);
                    managerName = rd.GetString(1);
                }
            }

            var sql = @"INSERT INTO solicitudesauditoria
                (TablaOrigen, IdSolicitud, Accion, CampoModificado,
                 ValoresAntes, ValoresDespues, ManagerID, ManagerName, RazonCambio)
                VALUES
                ('SOLICITUD', @id, @accion, @campo,
                 @antes, @despues, @mgrId, @mgrName, @razon)";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            cmd.Parameters.AddWithValue("@accion", accion);
            cmd.Parameters.AddWithValue("@campo", (object?)campo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@antes", (object?)valoresAntes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@despues", (object?)valoresDespues ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@mgrId", managerId);
            cmd.Parameters.AddWithValue("@mgrName", managerName);
            cmd.Parameters.AddWithValue("@razon", (object?)razon ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task EliminarPorValidadaAsync(bool validada)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlDet = "DELETE FROM DetalleSolicitud WHERE IdSolicitud IN (SELECT IdSolicitud FROM (SELECT IdSolicitud FROM Solicitudes WHERE Validada = @v) AS s)";
            using (var cmd = new MySqlCommand(sqlDet, conexion))
            {
                cmd.Parameters.AddWithValue("@v", validada);
                await cmd.ExecuteNonQueryAsync();
            }

            var sqlSol = "DELETE FROM Solicitudes WHERE Validada = @v";
            using (var cmd = new MySqlCommand(sqlSol, conexion))
            {
                cmd.Parameters.AddWithValue("@v", validada);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        public async Task EliminarSolicitudesAsync(List<int> ids)
        {
            if (ids.Count == 0) return;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var chunk in ids.Chunk(2000))
            {
                var paramNames = new string[chunk.Length];
                for (int i = 0; i < chunk.Length; i++)
                    paramNames[i] = $"@id{i}";
                var inClause = string.Join(",", paramNames);

                var sqlDet = $"DELETE FROM DetalleSolicitud WHERE IdSolicitud IN ({inClause})";
                using (var cmd = new MySqlCommand(sqlDet, conexion))
                {
                    for (int i = 0; i < chunk.Length; i++)
                        cmd.Parameters.AddWithValue($"@id{i}", chunk[i]);
                    await cmd.ExecuteNonQueryAsync();
                }

                var sqlSol = $"DELETE FROM Solicitudes WHERE IdSolicitud IN ({inClause})";
                using (var cmd = new MySqlCommand(sqlSol, conexion))
                {
                    for (int i = 0; i < chunk.Length; i++)
                        cmd.Parameters.AddWithValue($"@id{i}", chunk[i]);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        // =====================================================================
        // MAPEO
        // =====================================================================

        private Solicitud MapearSolicitud(MySqlDataReader reader)
        {
            var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
            var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
            var ordManagerID = reader.GetOrdinal("ManagerID");
            var ordRequestType = reader.GetOrdinal("RequestType");

            var ordIdSubtipo = reader.GetOrdinal("IdSubtipo");
            var ordCodigoSubtipo = reader.GetOrdinal("CodigoSubtipo");

            var ordIdCurrentRequestStatus = reader.GetOrdinal("IdCurrentRequestStatus");
            var ordCurrentRequestStatus = reader.GetOrdinal("CurrentRequestStatus");
            var ordCurrentRequestStatusDesc = reader.GetOrdinal("CurrentRequestStatusDesc");
            var ordDateCreated = reader.GetOrdinal("DateCreated");
            var ordDateFirstSubmitted = reader.GetOrdinal("DateFirstSubmitted");
            var ordDaysSinceFirstSubmission = reader.GetOrdinal("DaysSinceFirstSubmission");
            var ordCurrentRequestStatusDate = reader.GetOrdinal("CurrentRequestStatusDate");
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
                IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                RequestType = reader.IsDBNull(ordRequestType) ? null : reader.GetString(ordRequestType),

                IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                SubtipoObj = new SubtipoValido
                {
                    IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                    Codigo = reader.IsDBNull(ordCodigoSubtipo) ? null : reader.GetString(ordCodigoSubtipo)
                },

                IdCurrentRequestStatus = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : reader.GetInt32(ordIdCurrentRequestStatus),
                CurrentRequestStatusObj = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : new CurrentRequestStatus
                {
                    IdCurrentRequestStatus = reader.GetInt32(ordIdCurrentRequestStatus),
                    Nombre = reader.IsDBNull(ordCurrentRequestStatus) ? null : reader.GetString(ordCurrentRequestStatus)
                },

                CurrentRequestStatusDesc = reader.IsDBNull(ordCurrentRequestStatusDesc) ? null : reader.GetString(ordCurrentRequestStatusDesc),
                DateCreated = reader.IsDBNull(ordDateCreated) ? null : reader.GetDateTime(ordDateCreated),
                DateFirstSubmitted = reader.IsDBNull(ordDateFirstSubmitted) ? null : reader.GetDateTime(ordDateFirstSubmitted),
                DaysSinceFirstSubmission = reader.IsDBNull(ordDaysSinceFirstSubmission) ? 0 : reader.GetInt32(ordDaysSinceFirstSubmission),
                CurrentRequestStatusDate = reader.IsDBNull(ordCurrentRequestStatusDate) ? null : reader.GetDateTime(ordCurrentRequestStatusDate),
                Validada = reader.IsDBNull(ordValidada) ? false : reader.GetBoolean(ordValidada),

                Empleado = new Empleado
                {
                    IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                    NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? null : reader.GetString(ordNombreEmpleado),
                    EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? null : reader.GetString(ordEmployeeEmail),
                    CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? null : reader.GetString(ordCurrentEmployeePayrule),
                    CurrentEmployeeAccrualProfile = reader.IsDBNull(ordCurrentEmployeeAccrualProfile) ? null : reader.GetString(ordCurrentEmployeeAccrualProfile)
                },

                Manager = new Manager
                {
                    ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                    ManagerName = reader.IsDBNull(ordManagerName) ? null : reader.GetString(ordManagerName),
                    ManagerEmail = reader.IsDBNull(ordManagerEmail) ? null : reader.GetString(ordManagerEmail)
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
                        Codigo = reader.IsDBNull(ordCodigoDePago) ? null : reader.GetString(ordCodigoDePago)
                    },

                    AmountInHours = reader.IsDBNull(ordAmountInHours) ? 0 : reader.GetDecimal(ordAmountInHours),
                    CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? null : reader.GetString(ordCommentsNotes)
                }
            };
        }
    }
}
