using DocumentFormat.OpenXml.Bibliography;
using MySqlConnector;
using Org.BouncyCastle.Pqc.Crypto.Lms;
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
                var sql = @"INSERT IGNORE INTO Solicitudes 
                    (IdSolicitud, IdEmpleado, ManagerID, RequestType, RequestSubtype, DateCreated, 
                     DateFirstSubmitted, DaysSinceFirstSubmission, CurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada) 
                    VALUES (@id, @idEmp, @idMan, @reqType, @reqSub, @dCre, @dSub, @days, @status, @statusDate, @statusDesc, @validada)";

                using var cmd = new MySqlCommand(sql, conexion);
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

            //  SELECT de los 18 campos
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

            using var cmd = new MySqlCommand(sql, conexion);

            
            using var reader = await cmd.ExecuteReaderAsync();

            //Mapeo 
            while (await reader.ReadAsync())
            {
                var solicitud = new Solicitud
                {
                    // Datos Solicitud
                    IdSolicitud = reader["IdSolicitud"] != DBNull.Value ? Convert.ToInt32(reader["IdSolicitud"]) : 0,
                    IdEmpleado = reader["IdEmpleado"] != DBNull.Value ? Convert.ToInt32(reader["IdEmpleado"]) : 0,
                    ManagerID = reader["ManagerID"] != DBNull.Value ? Convert.ToInt32(reader["ManagerID"]) : 0,

                    RequestType = reader["RequestType"] as string,
                    RequestSubtype = reader["RequestSubtype"] as string,
                    CurrentRequestStatus = reader["CurrentRequestStatus"] as string,
                    CurrentRequestStatusDesc = reader["CurrentRequestStatusDesc"] as string,

                    DateCreated = reader["DateCreated"] != DBNull.Value ? Convert.ToDateTime(reader["DateCreated"]) : DateTime.MinValue,
                    DateFirstSubmitted = reader["DateFirstSubmitted"] != DBNull.Value ? Convert.ToDateTime(reader["DateFirstSubmitted"]) : DateTime.MinValue,
                    DaysSinceFirstSubmission = reader["DaysSinceFirstSubmission"] != DBNull.Value ? Convert.ToInt32(reader["DaysSinceFirstSubmission"]) : 0,
                    CurrentRequestStatusDate = reader["CurrentRequestStatusDate"] != DBNull.Value ? Convert.ToDateTime(reader["CurrentRequestStatusDate"]) : DateTime.MinValue,
                    Validada = reader["Validada"] != DBNull.Value && Convert.ToBoolean(reader["Validada"]),

                    // Datos del Empleado 
                    Empleado = new Empleado
                    {
                        IdEmpleado = reader["IdEmpleado"] != DBNull.Value ? Convert.ToInt32(reader["IdEmpleado"]) : 0,
                        NombreEmpleado = reader["NombreEmpleado"] as string,
                        EmployeeEmail = reader["EmployeeEmail"] as string,
                        CurrentEmployeePayrule = reader["CurrentEmployeePayrule"] as string,
                        CurrentEmployeeAccrualProfile = reader["CurrentEmployeeAccrualProfile"] as string
                    },

                    // Datos del Manager 
                    Manager = new Manager
                    {
                        ManagerID = reader["ManagerID"] != DBNull.Value ? Convert.ToInt32(reader["ManagerID"]) : 0,
                        ManagerName = reader["ManagerName"] as string,
                        ManagerEmail = reader["ManagerEmail"] as string
                    },

                    // Datos del Detalle 
                    detalles = new DetalleSolicitud
                    {
                        IdDetalle = reader["IdDetalle"] != DBNull.Value ? Convert.ToInt32(reader["IdDetalle"]) : 0,
                        FechaInicio = reader["FechaInicio"] != DBNull.Value ? Convert.ToDateTime(reader["FechaInicio"]) : DateTime.MinValue,
                        FechaFin = reader["FechaFin"] != DBNull.Value ? Convert.ToDateTime(reader["FechaFin"]) : DateTime.MinValue,
                        CodigoDePago = reader["CodigoDePago"] as string,
                        AmountInHours = reader["AmountInHours"] != DBNull.Value ? Convert.ToDecimal(reader["AmountInHours"]) : 0,
                        CommentsNotes = reader["CommentsNotes"] as string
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

            var sql = "UPDATE Solicitudes SET Validada = true WHERE IdSolicitud = @id";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ValidarTodasAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "UPDATE Solicitudes SET Validada = true WHERE Validada = false";
            using var cmd = new MySqlCommand(sql, conexion);
            await cmd.ExecuteNonQueryAsync();
        }
    }

}