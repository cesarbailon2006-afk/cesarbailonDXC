using MySqlConnector;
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
                WHERE s.Validada = true
                ORDER BY s.DateFirstSubmitted DESC";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new HistoricoViewModel
                {
                    IdEmpleado = reader.GetInt32("IdEmpleado"),
                    NombreEmpleado = reader.IsDBNull(reader.GetOrdinal("NombreEmpleado")) ? "" : reader.GetString("NombreEmpleado"),
                    EmployeeEmail = reader.IsDBNull(reader.GetOrdinal("EmployeeEmail")) ? "" : reader.GetString("EmployeeEmail"),
                    CurrentEmployeePayrule = reader.IsDBNull(reader.GetOrdinal("CurrentEmployeePayrule")) ? "" : reader.GetString("CurrentEmployeePayrule"),
                    ManagerID = reader.GetInt32("ManagerID"),
                    ManagerName = reader.IsDBNull(reader.GetOrdinal("ManagerName")) ? "" : reader.GetString("ManagerName"),
                    ManagerEmail = reader.IsDBNull(reader.GetOrdinal("ManagerEmail")) ? "" : reader.GetString("ManagerEmail"),
                    IdSolicitud = reader.GetInt32("IdSolicitud"),
                    RequestSubtype = reader.IsDBNull(reader.GetOrdinal("RequestSubtype")) ? "" : reader.GetString("RequestSubtype"),
                    Validada = reader.GetBoolean("Validada"),
                    DateCreated = reader.IsDBNull(reader.GetOrdinal("DateCreated")) ? null : reader.GetDateTime("DateCreated"),
                    DateFirstSubmitted = reader.GetDateTime("DateFirstSubmitted"),
                    CurrentRequestStatus = reader.IsDBNull(reader.GetOrdinal("CurrentRequestStatus")) ? "" : reader.GetString("CurrentRequestStatus"),
                    CurrentRequestStatusDate = reader.GetDateTime("CurrentRequestStatusDate"),
                    FechaInicio = reader.IsDBNull(reader.GetOrdinal("FechaInicio")) ? default : reader.GetDateTime("FechaInicio"),
                    FechaFin = reader.IsDBNull(reader.GetOrdinal("FechaFin")) ? default : reader.GetDateTime("FechaFin"),
                    CodigoDePago = reader.IsDBNull(reader.GetOrdinal("CodigoDePago")) ? "" : reader.GetString("CodigoDePago"),
                    AmountInHours = reader.IsDBNull(reader.GetOrdinal("AmountInHours")) ? null : reader.GetDecimal("AmountInHours"),
                    CommentsNotes = reader.IsDBNull(reader.GetOrdinal("CommentsNotes")) ? "" : reader.GetString("CommentsNotes")
                });
            }

            return lista;
        }
    }
}
