using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class HistoricoDAO
    {
        private readonly DbConnection _db;

        public HistoricoDAO(DbConnection db)
        {
            _db = db;
        }

        public async Task<List<HistoricoViewModel>> ObtenerHistoricoAsync()
        {
            var lista = new List<HistoricoViewModel>();

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT 
                    e.IdEmpleado,
                    e.NombreEmpleado,
                    e.EmployeeEmail,
                    e.CurrentEmployeePayrule,
                    m.ManagerID,
                    m.ManagerName,
                    m.ManagerEmail,
                    s.IdSolicitud,
                    s.RequestSubtype,
                    s.DateCreated,
                    s.DateFirstSubmitted,
                    s.CurrentRequestStatus,
                    s.CurrentRequestStatusDate,
                    s.Validada,
                    d.FechaInicio,
                    d.FechaFin,
                    d.CodigoDePago,
                    d.AmountInHours,
                    d.CommentsNotes
                FROM Solicitudes s
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                WHERE s.Validada = 1
                ORDER BY s.DateFirstSubmitted DESC";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
                var ordNombreEmpleado = reader.GetOrdinal("NombreEmpleado");
                var ordEmployeeEmail = reader.GetOrdinal("EmployeeEmail");
                var ordCurrentEmployeePayrule = reader.GetOrdinal("CurrentEmployeePayrule");
                var ordManagerID = reader.GetOrdinal("ManagerID");
                var ordManagerName = reader.GetOrdinal("ManagerName");
                var ordManagerEmail = reader.GetOrdinal("ManagerEmail");
                var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
                var ordRequestSubtype = reader.GetOrdinal("RequestSubtype");
                var ordValidada = reader.GetOrdinal("Validada");
                var ordDateCreated = reader.GetOrdinal("DateCreated");
                var ordDateFirstSubmitted = reader.GetOrdinal("DateFirstSubmitted");
                var ordCurrentRequestStatus = reader.GetOrdinal("CurrentRequestStatus");
                var ordCurrentRequestStatusDate = reader.GetOrdinal("CurrentRequestStatusDate");
                var ordFechaInicio = reader.GetOrdinal("FechaInicio");
                var ordFechaFin = reader.GetOrdinal("FechaFin");
                var ordCodigoDePago = reader.GetOrdinal("CodigoDePago");
                var ordAmountInHours = reader.GetOrdinal("AmountInHours");
                var ordCommentsNotes = reader.GetOrdinal("CommentsNotes");

                lista.Add(new HistoricoViewModel
                {
                    IdEmpleado = reader.GetInt32(ordIdEmpleado),
                    NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? "" : reader.GetString(ordNombreEmpleado),
                    EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? "" : reader.GetString(ordEmployeeEmail),
                    CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? "" : reader.GetString(ordCurrentEmployeePayrule),
                    ManagerID = reader.GetInt32(ordManagerID),
                    ManagerName = reader.IsDBNull(ordManagerName) ? "" : reader.GetString(ordManagerName),
                    ManagerEmail = reader.IsDBNull(ordManagerEmail) ? "" : reader.GetString(ordManagerEmail),
                    IdSolicitud = reader.GetInt32(ordIdSolicitud),
                    RequestSubtype = reader.IsDBNull(ordRequestSubtype) ? "" : reader.GetString(ordRequestSubtype),
                    Validada = reader.GetBoolean(ordValidada),
                    DateCreated = reader.IsDBNull(ordDateCreated) ? null : reader.GetDateTime(ordDateCreated),
                    DateFirstSubmitted = reader.GetDateTime(ordDateFirstSubmitted),
                    CurrentRequestStatus = reader.IsDBNull(ordCurrentRequestStatus) ? "" : reader.GetString(ordCurrentRequestStatus),
                    CurrentRequestStatusDate = reader.GetDateTime(ordCurrentRequestStatusDate),
                    FechaInicio = reader.IsDBNull(ordFechaInicio) ? default : reader.GetDateTime(ordFechaInicio),
                    FechaFin = reader.IsDBNull(ordFechaFin) ? default : reader.GetDateTime(ordFechaFin),
                    CodigoDePago = reader.IsDBNull(ordCodigoDePago) ? "" : reader.GetString(ordCodigoDePago),
                    AmountInHours = reader.IsDBNull(ordAmountInHours) ? null : reader.GetDecimal(ordAmountInHours),
                    CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? "" : reader.GetString(ordCommentsNotes)
                });
            }

            return lista;
        }
    }
}
