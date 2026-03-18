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

            //traemos las columnas necesarias 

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

            while (await reader.ReadAsync())
            {
                var solicitud = new Solicitud
                {
                    // DATOS SOLICITUD
                    IdSolicitud = reader.GetInt32("IdSolicitud"),
                    IdEmpleado = reader.IsDBNull(reader.GetOrdinal("IdEmpleado")) ? 0 : reader.GetInt32("IdEmpleado"),
                    ManagerID = reader.IsDBNull(reader.GetOrdinal("ManagerID")) ? 0 : reader.GetInt32("ManagerID"),

                    RequestType = reader.IsDBNull(reader.GetOrdinal("RequestType")) ? null : reader.GetString("RequestType"),
                    RequestSubtype = reader.IsDBNull(reader.GetOrdinal("RequestSubtype")) ? null : reader.GetString("RequestSubtype"),
                    CurrentRequestStatus = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatus")) ? null : reader.GetString("CurrentRequestStatus"),
                    CurrentRequestStatusDesc = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatusDesc")) ? null : reader.GetString("CurrentRequestStatusDesc"),

                    DateCreated = reader.IsDBNull(reader.GetOrdinal("DateCreated")) ? DateTime.MinValue : reader.GetDateTime("DateCreated"),
                    DateFirstSubmitted = reader.IsDBNull(reader.GetOrdinal("DateFirstSubmitted")) ? DateTime.MinValue : reader.GetDateTime("DateFirstSubmitted"),
                    DaysSinceFirstSubmission = reader.IsDBNull(reader.GetOrdinal("DaysSinceFirstSubmission")) ? 0 : reader.GetInt32("DaysSinceFirstSubmission"),
                    CurrentRequestStatusDate = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatusDate")) ? DateTime.MinValue : reader.GetDateTime("CurrentRequestStatusDate"),


                    Validada = reader.IsDBNull(reader.GetOrdinal("Validada")) ? false : reader.GetBoolean("Validada"),

                    //DATOS DEL EMPLEADO
                    Empleado = new Empleado
                    {
                        IdEmpleado = reader.IsDBNull(reader.GetOrdinal("IdEmpleado")) ? 0 : reader.GetInt32("IdEmpleado"),
                        NombreEmpleado = reader.IsDBNull(reader.GetOrdinal("NombreEmpleado")) ? null : reader.GetString("NombreEmpleado"),
                        EmployeeEmail = reader.IsDBNull(reader.GetOrdinal("EmployeeEmail")) ? null : reader.GetString("EmployeeEmail"),
                        CurrentEmployeePayrule = reader.IsDBNull(reader.GetOrdinal("CurrentEmployeePayrule")) ? null : reader.GetString("CurrentEmployeePayrule"),
                        CurrentEmployeeAccrualProfile = reader.IsDBNull(reader.GetOrdinal("CurrentEmployeeAccrualProfile")) ? null : reader.GetString("CurrentEmployeeAccrualProfile")
                    },

                    // DATOS DEL MANAGER 
                    Manager = new Manager
                    {
                        ManagerID = reader.IsDBNull(reader.GetOrdinal("ManagerID")) ? 0 : reader.GetInt32("ManagerID"),
                        ManagerName = reader.IsDBNull(reader.GetOrdinal("ManagerName")) ? null : reader.GetString("ManagerName"),
                        ManagerEmail = reader.IsDBNull(reader.GetOrdinal("ManagerEmail")) ? null : reader.GetString("ManagerEmail")
                    },

                    // DATOS DEL DETALLE 
                    detalles = new DetalleSolicitud
                    {
                        IdDetalle = reader.IsDBNull(reader.GetOrdinal("IdDetalle")) ? 0 : reader.GetInt32("IdDetalle"),
                        IdSolicitud = reader.GetInt32("IdSolicitud"),
                        FechaInicio = reader.IsDBNull(reader.GetOrdinal("FechaInicio")) ? DateTime.MinValue : reader.GetDateTime("FechaInicio"),
                        FechaFin = reader.IsDBNull(reader.GetOrdinal("FechaFin")) ? DateTime.MinValue : reader.GetDateTime("FechaFin"),
                        CodigoDePago = reader.IsDBNull(reader.GetOrdinal("CodigoDePago")) ? null : reader.GetString("CodigoDePago"),
                        AmountInHours = reader.IsDBNull(reader.GetOrdinal("AmountInHours")) ? 0 : reader.GetDecimal("AmountInHours"),
                        CommentsNotes = reader.IsDBNull(reader.GetOrdinal("CommentsNotes")) ? null : reader.GetString("CommentsNotes")
                    }
                };

                solicitudes.Add(solicitud);
            }
            return solicitudes;
        }

        // Actualiza la validacion de la solicitud 
        public async Task ValidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "UPDATE Solicitudes SET Validada = 1 WHERE IdSolicitud = @id";

            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);

            await cmd.ExecuteNonQueryAsync();
        }


        public async Task<Solicitud> ObtenerPorIdAsync(int id)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT 
            s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType, s.RequestSubtype, 
            s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission, 
            s.CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
            e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
            m.ManagerName, m.ManagerEmail,
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        WHERE s.IdSolicitud = @id";

            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", id);
            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return new Solicitud
                {
                    IdSolicitud = reader.GetInt32("IdSolicitud"),
                    IdEmpleado = reader.IsDBNull(reader.GetOrdinal("IdEmpleado")) ? 0 : reader.GetInt32("IdEmpleado"),
                    ManagerID = reader.IsDBNull(reader.GetOrdinal("ManagerID")) ? 0 : reader.GetInt32("ManagerID"),
                    RequestType = reader.IsDBNull(reader.GetOrdinal("RequestType")) ? null : reader.GetString("RequestType"),
                    RequestSubtype = reader.IsDBNull(reader.GetOrdinal("RequestSubtype")) ? null : reader.GetString("RequestSubtype"),
                    CurrentRequestStatus = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatus")) ? null : reader.GetString("CurrentRequestStatus"),
                    CurrentRequestStatusDesc = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatusDesc")) ? null : reader.GetString("CurrentRequestStatusDesc"),
                    DateCreated = reader.IsDBNull(reader.GetOrdinal("DateCreated")) ? DateTime.MinValue : reader.GetDateTime("DateCreated"),
                    DateFirstSubmitted = reader.IsDBNull(reader.GetOrdinal("DateFirstSubmitted")) ? DateTime.MinValue : reader.GetDateTime("DateFirstSubmitted"),
                    DaysSinceFirstSubmission = reader.IsDBNull(reader.GetOrdinal("DaysSinceFirstSubmission")) ? 0 : reader.GetInt32("DaysSinceFirstSubmission"),
                    CurrentRequestStatusDate = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatusDate")) ? DateTime.MinValue : reader.GetDateTime("CurrentRequestStatusDate"),
                    Validada = reader.IsDBNull(reader.GetOrdinal("Validada")) ? false : reader.GetBoolean("Validada"),

                    Empleado = new Empleado
                    {
                        IdEmpleado = reader.IsDBNull(reader.GetOrdinal("IdEmpleado")) ? 0 : reader.GetInt32("IdEmpleado"),
                        NombreEmpleado = reader.IsDBNull(reader.GetOrdinal("NombreEmpleado")) ? null : reader.GetString("NombreEmpleado"),
                        EmployeeEmail = reader.IsDBNull(reader.GetOrdinal("EmployeeEmail")) ? null : reader.GetString("EmployeeEmail"),
                        CurrentEmployeePayrule = reader.IsDBNull(reader.GetOrdinal("CurrentEmployeePayrule")) ? null : reader.GetString("CurrentEmployeePayrule"),
                        CurrentEmployeeAccrualProfile = reader.IsDBNull(reader.GetOrdinal("CurrentEmployeeAccrualProfile")) ? null : reader.GetString("CurrentEmployeeAccrualProfile")
                    },

                    Manager = new Manager
                    {
                        ManagerID = reader.IsDBNull(reader.GetOrdinal("ManagerID")) ? 0 : reader.GetInt32("ManagerID"),
                        ManagerName = reader.IsDBNull(reader.GetOrdinal("ManagerName")) ? null : reader.GetString("ManagerName"),
                        ManagerEmail = reader.IsDBNull(reader.GetOrdinal("ManagerEmail")) ? null : reader.GetString("ManagerEmail")
                    },

                    detalles = new DetalleSolicitud
                    {
                        IdDetalle = reader.IsDBNull(reader.GetOrdinal("IdDetalle")) ? 0 : reader.GetInt32("IdDetalle"),
                        IdSolicitud = reader.GetInt32("IdSolicitud"),
                        FechaInicio = reader.IsDBNull(reader.GetOrdinal("FechaInicio")) ? DateTime.MinValue : reader.GetDateTime("FechaInicio"),
                        FechaFin = reader.IsDBNull(reader.GetOrdinal("FechaFin")) ? DateTime.MinValue : reader.GetDateTime("FechaFin"),
                        CodigoDePago = reader.IsDBNull(reader.GetOrdinal("CodigoDePago")) ? null : reader.GetString("CodigoDePago"),
                        AmountInHours = reader.IsDBNull(reader.GetOrdinal("AmountInHours")) ? 0 : reader.GetDecimal("AmountInHours"),
                        CommentsNotes = reader.IsDBNull(reader.GetOrdinal("CommentsNotes")) ? null : reader.GetString("CommentsNotes")
                    }
                };
            }
            return null;
        }

        public async Task ActualizarAsync(Solicitud solicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"UPDATE Solicitudes 
                SET IdEmpleado = @idEmp,
                    ManagerID = @idMan,
                    RequestType = @reqType, 
                    RequestSubtype = @reqSub, 
                    DateCreated = @dCre,
                    DateFirstSubmitted = @dSub,
                    DaysSinceFirstSubmission = @days,
                    CurrentRequestStatus = @status, 
                    CurrentRequestStatusDate = @statusDate,
                    CurrentRequestStatusDesc = @statusDesc,
                    Validada = @validada
                WHERE IdSolicitud = @id";

            using var cmd = new MySqlCommand(sql, conexion);

            cmd.Parameters.AddWithValue("@id", solicitud.IdSolicitud);
            cmd.Parameters.AddWithValue("@idEmp", solicitud.IdEmpleado);
            cmd.Parameters.AddWithValue("@idMan", solicitud.ManagerID);
            cmd.Parameters.AddWithValue("@reqType", solicitud.RequestType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@reqSub", solicitud.RequestSubtype ?? (object)DBNull.Value);

            cmd.Parameters.AddWithValue("@dCre", solicitud.DateCreated);
            cmd.Parameters.AddWithValue("@dSub", solicitud.DateFirstSubmitted);
            cmd.Parameters.AddWithValue("@days", solicitud.DaysSinceFirstSubmission);
            cmd.Parameters.AddWithValue("@status", solicitud.CurrentRequestStatus ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@statusDate", solicitud.CurrentRequestStatusDate);
            cmd.Parameters.AddWithValue("@statusDesc", solicitud.CurrentRequestStatusDesc ?? (object)DBNull.Value);

            cmd.Parameters.AddWithValue("@validada", solicitud.Validada);

            await cmd.ExecuteNonQueryAsync();
        }


    }

}