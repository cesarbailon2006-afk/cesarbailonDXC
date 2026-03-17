using MySqlConnector;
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
                     DateFirstSubmitted, DaysSinceFirstSubmission, CurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc) 
                    VALUES (@id, @idEmp, @idMan, @reqType, @reqSub, @dCre, @dSub, @days, @status, @statusDate, @statusDesc)";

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

                int rowsAffected = await cmd.ExecuteNonQueryAsync();

                // Si la solicitud se insertó (no estaba duplicada), guardamos su detalle
                if (rowsAffected > 0 && s.detalles != null)
                {
                    await _detalleDAO.InsertarAsync(s.detalles, conexion);
                }
            }
        }
    }
}