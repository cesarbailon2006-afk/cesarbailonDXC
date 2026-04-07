using DocumentFormat.OpenXml.Vml.Spreadsheet;
using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class SolicitudDAO
    {
        private readonly DbConnection _db;
        private readonly DetalleSolicitudDAO _detalleDAO;

        public SolicitudDAO(DbConnection db, DetalleSolicitudDAO detalleDAO)
        {
            _db = db;
            _detalleDAO = detalleDAO;
        }

        public async Task InsertarListaAsync(List<Solicitud> solicitudes)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var s in solicitudes)
            {
                var sql = @"IF NOT EXISTS (SELECT 1 FROM Solicitudes WHERE IdSolicitud = @id)
            INSERT INTO Solicitudes 
            (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo, DateCreated, 
             DateFirstSubmitted, DaysSinceFirstSubmission, IdCurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada) 
            VALUES (@id, @idEmp, @idMan, @reqType, @idSubtipo, @dCre, @dSub, @days, @idStatus, @statusDate, @statusDesc, @validada)";

                using var cmd = new SqlCommand(sql, conexion);
                cmd.Parameters.AddWithValue("@id", s.IdSolicitud);
                cmd.Parameters.AddWithValue("@idEmp", s.IdEmpleado);
                cmd.Parameters.AddWithValue("@idMan", s.ManagerID);
                cmd.Parameters.AddWithValue("@reqType", s.RequestType ?? (object)DBNull.Value);
                
               
                cmd.Parameters.AddWithValue("@idSubtipo", s.SubtipoObj.IdSubtipo);

                cmd.Parameters.AddWithValue("@dCre", s.DateCreated ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@dSub", s.DateFirstSubmitted ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@days", s.DaysSinceFirstSubmission);

                if (s.CurrentRequestStatusObj != null && s.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                    cmd.Parameters.AddWithValue("@idStatus", s.CurrentRequestStatusObj.IdCurrentRequestStatus);
                else if (s.IdCurrentRequestStatus.HasValue)
                    cmd.Parameters.AddWithValue("@idStatus", s.IdCurrentRequestStatus.Value);
                else
                    cmd.Parameters.AddWithValue("@idStatus", DBNull.Value);

                cmd.Parameters.AddWithValue("@statusDate", s.CurrentRequestStatusDate ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@statusDesc", s.CurrentRequestStatusDesc ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@validada", s.Validada);

                int rowsAffected = await cmd.ExecuteNonQueryAsync();

                if (rowsAffected > 0 && s.detalles != null)
                {
                    if (s.detalles.CodigoDePagoObj != null && s.detalles.CodigoDePagoObj.IdCodigoDePago > 0)
                    {
                        s.detalles.IdCodigoDePago = s.detalles.CodigoDePagoObj.IdCodigoDePago;
                    }
                    await _detalleDAO.InsertarAsync(s.detalles, conexion);
                }
            }
        }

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
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.Validada = 0";

            using var cmd = new SqlCommand(sql, conexion);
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
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DesvalidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "UPDATE Solicitudes SET Validada = 0 WHERE IdSolicitud = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Solicitud> ObtenerPorIdAsync(int id)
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
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.IdSolicitud = @id";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", id);
            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapearSolicitud(reader);
            }
            return null;
        }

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

            using var cmd1 = new SqlCommand(sqlSol, conexion);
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
                using var cmd2 = new SqlCommand(sqlEmp, conexion);
                cmd2.Parameters.AddWithValue("@idEmp", solicitud.IdEmpleado);
                cmd2.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Empleado.NombreEmpleado) ? (object)DBNull.Value : solicitud.Empleado.NombreEmpleado);
                cmd2.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Empleado.EmployeeEmail) ? (object)DBNull.Value : solicitud.Empleado.EmployeeEmail);
                cmd2.Parameters.AddWithValue("@pay", string.IsNullOrEmpty(solicitud.Empleado.CurrentEmployeePayrule) ? (object)DBNull.Value : solicitud.Empleado.CurrentEmployeePayrule);
                await cmd2.ExecuteNonQueryAsync();
            }

            if (solicitud.Manager != null)
            {
                var sqlMan = @"UPDATE Managers SET ManagerName = @nom, ManagerEmail = @email WHERE ManagerID = @idMan";
                using var cmd3 = new SqlCommand(sqlMan, conexion);
                cmd3.Parameters.AddWithValue("@idMan", solicitud.ManagerID);
                cmd3.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Manager.ManagerName) ? (object)DBNull.Value : solicitud.Manager.ManagerName);
                cmd3.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Manager.ManagerEmail) ? (object)DBNull.Value : solicitud.Manager.ManagerEmail);
                await cmd3.ExecuteNonQueryAsync();
            }

            if (solicitud.detalles != null)
            {
                var sqlDet = @"UPDATE DetalleSolicitud SET FechaInicio = @fIni, FechaFin = @fFin, IdCodigoDePago = @idCod, AmountInHours = @horas, CommentsNotes = @comentarios WHERE IdSolicitud = @idSol";
                using var cmd4 = new SqlCommand(sqlDet, conexion);
                cmd4.Parameters.AddWithValue("@idSol", solicitud.IdSolicitud);
                cmd4.Parameters.AddWithValue("@fIni", solicitud.detalles.FechaInicio ?? (object)DBNull.Value);
                cmd4.Parameters.AddWithValue("@fFin", solicitud.detalles.FechaFin ?? (object)DBNull.Value);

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

        public async Task EliminarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlDetalle = "DELETE FROM DetalleSolicitud WHERE IdSolicitud = @id";
            using var cmdDetalle = new SqlCommand(sqlDetalle, conexion);
            cmdDetalle.Parameters.AddWithValue("@id", idSolicitud);
            await cmdDetalle.ExecuteNonQueryAsync();

            var sqlSolicitud = "DELETE FROM Solicitudes WHERE IdSolicitud = @id";
            using var cmdSolicitud = new SqlCommand(sqlSolicitud, conexion);
            cmdSolicitud.Parameters.AddWithValue("@id", idSolicitud);
            await cmdSolicitud.ExecuteNonQueryAsync();
        }

        // METODO AUXILIAR PARA MAPEAR 
        private Solicitud MapearSolicitud(SqlDataReader reader)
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