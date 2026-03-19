using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class SolicitudDAO
    {
        private readonly DbConnection _db;
        private readonly DetalleSolicitudDAO _detalleDAO;

        // Inyectamos la conexión y el DAO de detalles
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
                    (IdSolicitud, IdEmpleado, ManagerID, RequestType, RequestSubtype, DateCreated, 
                     DateFirstSubmitted, DaysSinceFirstSubmission, CurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada) 
                    VALUES (@id, @idEmp, @idMan, @reqType, @reqSub, @dCre, @dSub, @days, @status, @statusDate, @statusDesc, @validada)";

                using var cmd = new SqlCommand(sql, conexion);
                cmd.Parameters.AddWithValue("@id", s.IdSolicitud);
                cmd.Parameters.AddWithValue("@idEmp", s.IdEmpleado);
                cmd.Parameters.AddWithValue("@idMan", s.ManagerID);
                cmd.Parameters.AddWithValue("@reqType", s.RequestType);
                cmd.Parameters.AddWithValue("@reqSub", s.RequestSubtype);
                cmd.Parameters.AddWithValue("@dCre", s.DateCreated);
                cmd.Parameters.AddWithValue("@dSub", s.DateFirstSubmitted);
                cmd.Parameters.AddWithValue("@days", s.DaysSinceFirstSubmission);
                cmd.Parameters.AddWithValue("@status", s.CurrentRequestStatus);
                cmd.Parameters.AddWithValue("@statusDate", s.CurrentRequestStatusDate);
                cmd.Parameters.AddWithValue("@statusDesc", s.CurrentRequestStatusDesc);
                cmd.Parameters.AddWithValue("@validada", s.Validada);

                int rowsAffected = await cmd.ExecuteNonQueryAsync();

                // Si la solicitud se insertó (no estaba duplicada), guardamos su detalle
                if (rowsAffected > 0 && s.detalles != null)
                {
                    await _detalleDAO.InsertarAsync(s.detalles, conexion);
                }
            }

        }

        public async Task<List<Solicitud>> ObtenerTodasAsync()
        {
            var solicitudes = new List<Solicitud>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // traemos las columnas necesarias y sin duplicados.
            
            var sql = @"
            SELECT 
                s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType, s.RequestSubtype, 
                s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission, 
                s.CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
                e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
                m.ManagerName, m.ManagerEmail,
                d.IdDetalle, d.FechaInicio, d.FechaFin, d.HoraInicio, d.CodigoDePago, d.AmountInHours, d.CommentsNotes
            FROM Solicitudes s
            LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
            LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
            LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
                var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
                var ordManagerID = reader.GetOrdinal("ManagerID");
                var ordRequestType = reader.GetOrdinal("RequestType");
                var ordRequestSubtype = reader.GetOrdinal("RequestSubtype");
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
                var ordCodigoDePago = reader.GetOrdinal("CodigoDePago");
                var ordAmountInHours = reader.GetOrdinal("AmountInHours");
                var ordCommentsNotes = reader.GetOrdinal("CommentsNotes");

                var solicitud = new Solicitud
                {
                    // DATOS SOLICITUD 
                    IdSolicitud = reader.GetInt32(ordIdSolicitud),
                    IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                    ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),

                    RequestType = reader.IsDBNull(ordRequestType) ? null : reader.GetString(ordRequestType),
                    RequestSubtype = reader.IsDBNull(ordRequestSubtype) ? null : reader.GetString(ordRequestSubtype),
                    CurrentRequestStatus = reader.IsDBNull(ordCurrentRequestStatus) ? null : reader.GetString(ordCurrentRequestStatus),
                    CurrentRequestStatusDesc = reader.IsDBNull(ordCurrentRequestStatusDesc) ? null : reader.GetString(ordCurrentRequestStatusDesc),

                    DateCreated = reader.IsDBNull(ordDateCreated) ? DateTime.MinValue : reader.GetDateTime(ordDateCreated),
                    DateFirstSubmitted = reader.IsDBNull(ordDateFirstSubmitted) ? DateTime.MinValue : reader.GetDateTime(ordDateFirstSubmitted),
                    DaysSinceFirstSubmission = reader.IsDBNull(ordDaysSinceFirstSubmission) ? 0 : reader.GetInt32(ordDaysSinceFirstSubmission),
                    CurrentRequestStatusDate = reader.IsDBNull(ordCurrentRequestStatusDate) ? DateTime.MinValue : reader.GetDateTime(ordCurrentRequestStatusDate),

                    Validada = reader.IsDBNull(ordValidada) ? false : reader.GetBoolean(ordValidada),

                    //DATOS DEL EMPLEADO
                    Empleado = new Empleado
                    {
                        IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                        NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? null : reader.GetString(ordNombreEmpleado),
                        EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? null : reader.GetString(ordEmployeeEmail),
                        CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? null : reader.GetString(ordCurrentEmployeePayrule),
                        CurrentEmployeeAccrualProfile = reader.IsDBNull(ordCurrentEmployeeAccrualProfile) ? null : reader.GetString(ordCurrentEmployeeAccrualProfile)
                    },

                    //DATOS DEL MANAGER
                    Manager = new Manager
                    {
                        ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                        ManagerName = reader.IsDBNull(ordManagerName) ? null : reader.GetString(ordManagerName),
                        ManagerEmail = reader.IsDBNull(ordManagerEmail) ? null : reader.GetString(ordManagerEmail)
                    },

                    //DATOS DEL DETALLE
                    detalles = new DetalleSolicitud
                    {
                        IdDetalle = reader.IsDBNull(ordIdDetalle) ? 0 : reader.GetInt32(ordIdDetalle),
                        IdSolicitud = reader.GetInt32(ordIdSolicitud),
                        FechaInicio = reader.IsDBNull(ordFechaInicio) ? DateTime.MinValue : reader.GetDateTime(ordFechaInicio),
                        FechaFin = reader.IsDBNull(ordFechaFin) ? DateTime.MinValue : reader.GetDateTime(ordFechaFin),
                        CodigoDePago = reader.IsDBNull(ordCodigoDePago) ? null : reader.GetString(ordCodigoDePago),
                        AmountInHours = reader.IsDBNull(ordAmountInHours) ? 0 : reader.GetDecimal(ordAmountInHours),
                        CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? null : reader.GetString(ordCommentsNotes)
                    }
                };

                solicitudes.Add(solicitud);
            }
            return solicitudes;
        }
        public async Task ValidarAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "UPDATE Solicitudes SET Validada = 1 WHERE IdSolicitud = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ValidarTodasAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "UPDATE Solicitudes SET Validada = 1 WHERE Validada = 0";
            using var cmd = new SqlCommand(sql, conexion);
            await cmd.ExecuteNonQueryAsync();
        }
    }

}