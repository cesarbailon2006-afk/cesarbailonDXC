using Microsoft.Data.SqlClient;
using ClosedXML.Excel;
using ProyectoExcel.Models.DAO;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ProyectoExcel.Services
{
    public class MySqlReaderService
    {
        private readonly DbConnection _db;

        public MySqlReaderService(DbConnection db)
        {
            _db = db;
        }
     
        /// Genera un archivo Excel con los 30 campos solo para los IDs de solicitud indicados
        
        public async Task<MemoryStream> ExportarHistoricoExcelAsync(List<int> idsSolicitudes)
        {
            // Crear el Excel base
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Histórico");

            // Cabeceras (se mantienen igual)
            worksheet.Cell(1, 1).Value = "Id. del empleado";
            worksheet.Cell(1, 2).Value = "Nombre del empleado";
            worksheet.Cell(1, 3).Value = "Employee Email";
            worksheet.Cell(1, 4).Value = "Current Employee Payrule";
            worksheet.Cell(1, 5).Value = "Current Employee Accrual Profile";
            worksheet.Cell(1, 6).Value = "Manager ID";
            worksheet.Cell(1, 7).Value = "Manager Name";
            worksheet.Cell(1, 8).Value = "Manager Email";
            worksheet.Cell(1, 9).Value = "Request Type";
            worksheet.Cell(1, 10).Value = "Request Subtype";
            worksheet.Cell(1, 11).Value = "Date Created";
            worksheet.Cell(1, 12).Value = "Date First Submitted";
            worksheet.Cell(1, 13).Value = "Days Since First Submission";
            worksheet.Cell(1, 14).Value = "Current Request Status";
            worksheet.Cell(1, 15).Value = "Current Request Status Date";
            worksheet.Cell(1, 16).Value = "Current Request Status Desc";
            worksheet.Cell(1, 17).Value = "Fecha Inicio";
            worksheet.Cell(1, 18).Value = "Fecha Fin";
            worksheet.Cell(1, 19).Value = "Hora Inicio";
            worksheet.Cell(1, 20).Value = "Código de Pago";
            worksheet.Cell(1, 21).Value = "Amount In Hours";
            worksheet.Cell(1, 22).Value = "Symbolic Source Type";
            worksheet.Cell(1, 23).Value = "Symbolic Amount Type";
            worksheet.Cell(1, 24).Value = "Unavailable Amount Hours";
            worksheet.Cell(1, 25).Value = "Override Shift";
            worksheet.Cell(1, 26).Value = "Create Open Shift";
            worksheet.Cell(1, 27).Value = "Automatic Approval";
            worksheet.Cell(1, 28).Value = "Id Solicitud";
            worksheet.Cell(1, 29).Value = "Comments/Notes";
            worksheet.Cell(1, 30).Value = "Validada";

            var headerRange = worksheet.Range(1, 1, 1, 30);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;

            // Si no hay IDs que exportar, devolvemos el excel solo con las cabeceras
            if (idsSolicitudes == null || !idsSolicitudes.Any())
            {
                worksheet.Columns().AdjustToContents();
                var emptyStream = new MemoryStream();
                workbook.SaveAs(emptyStream);
                emptyStream.Position = 0;
                return emptyStream;
            }

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Convertimos la lista de ids a un string 
            var idsString = string.Join(",", idsSolicitudes);

            var sql = $@"SELECT 
                    e.IdEmpleado, e.NombreEmpleado, e.EmployeeEmail, 
                    e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
                    m.ManagerID, m.ManagerName, m.ManagerEmail,
                    s.RequestType, s.RequestSubtype, s.DateCreated, s.DateFirstSubmitted,
                    s.DaysSinceFirstSubmission, s.CurrentRequestStatus, s.CurrentRequestStatusDate,
                    s.CurrentRequestStatusDesc,
                    d.FechaInicio, d.FechaFin, d.HoraInicio, d.CodigoDePago,
                    d.AmountInHours, d.SymbolicSourceType, d.SymbolicAmountType,
                    d.UnavailableAmountHours, d.OverrideShift, d.CreateOpenShift,
                    d.AutomaticApproval, s.IdSolicitud, d.CommentsNotes, s.Validada
                FROM Solicitudes s
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                WHERE s.IdSolicitud IN ({idsString})
                ORDER BY s.IdSolicitud";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            // Llenar datos
            int fila = 2;
            while (await reader.ReadAsync())
            {
                worksheet.Cell(fila, 1).Value = reader.GetInt32(0);
                worksheet.Cell(fila, 2).Value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                worksheet.Cell(fila, 3).Value = reader.IsDBNull(2) ? "" : reader.GetString(2);
                worksheet.Cell(fila, 4).Value = reader.IsDBNull(3) ? "" : reader.GetString(3);
                worksheet.Cell(fila, 5).Value = reader.IsDBNull(4) ? "" : reader.GetString(4);
                worksheet.Cell(fila, 6).Value = reader.GetInt32(5);
                worksheet.Cell(fila, 7).Value = reader.IsDBNull(6) ? "" : reader.GetString(6);
                worksheet.Cell(fila, 8).Value = reader.IsDBNull(7) ? "" : reader.GetString(7);
                worksheet.Cell(fila, 9).Value = reader.IsDBNull(8) ? "" : reader.GetString(8);
                worksheet.Cell(fila, 10).Value = reader.IsDBNull(9) ? "" : reader.GetString(9);
                worksheet.Cell(fila, 11).Value = reader.IsDBNull(10) ? "" : reader.GetDateTime(10);
                worksheet.Cell(fila, 12).Value = reader.IsDBNull(11) ? "" : reader.GetDateTime(11);
                worksheet.Cell(fila, 13).Value = reader.IsDBNull(12) ? 0 : reader.GetInt32(12);
                worksheet.Cell(fila, 14).Value = reader.IsDBNull(13) ? "" : reader.GetString(13);
                worksheet.Cell(fila, 15).Value = reader.IsDBNull(14) ? "" : reader.GetDateTime(14);
                worksheet.Cell(fila, 16).Value = reader.IsDBNull(15) ? "" : reader.GetString(15);
                worksheet.Cell(fila, 17).Value = reader.IsDBNull(16) ? "" : reader.GetDateTime(16);
                worksheet.Cell(fila, 18).Value = reader.IsDBNull(17) ? "" : reader.GetDateTime(17);
                worksheet.Cell(fila, 19).Value = reader.IsDBNull(18) ? "" : reader.GetTimeSpan(18).ToString(@"hh\:mm");
                worksheet.Cell(fila, 20).Value = reader.IsDBNull(19) ? "" : reader.GetString(19);
                worksheet.Cell(fila, 21).Value = reader.IsDBNull(20) ? 0 : reader.GetDecimal(20);
                worksheet.Cell(fila, 22).Value = reader.IsDBNull(21) ? "" : reader.GetString(21);
                worksheet.Cell(fila, 23).Value = reader.IsDBNull(22) ? "" : reader.GetString(22);
                worksheet.Cell(fila, 24).Value = reader.IsDBNull(23) ? 0 : reader.GetDecimal(23);
                worksheet.Cell(fila, 25).Value = reader.IsDBNull(24) ? "No" : (reader.GetBoolean(24) ? "Yes" : "No");
                worksheet.Cell(fila, 26).Value = reader.IsDBNull(25) ? "No" : (reader.GetBoolean(25) ? "Yes" : "No");
                worksheet.Cell(fila, 27).Value = reader.IsDBNull(26) ? "No" : (reader.GetBoolean(26) ? "Yes" : "No");
                worksheet.Cell(fila, 28).Value = reader.GetInt32(27);
                worksheet.Cell(fila, 29).Value = reader.IsDBNull(28) ? "" : reader.GetString(28);
                worksheet.Cell(fila, 30).Value = reader.IsDBNull(29) ? "No" : (reader.GetBoolean(29) ? "Yes" : "No");
                fila++;
            }

            worksheet.Columns().AdjustToContents();

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        // Genera un archivo Excel con todos los datos de la base de datos GestionSolicitudes

        public async Task<MemoryStream> ExportarExcelAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Query que obtiene todos los campos en una sola consulta
            var sql = @"SELECT 
                            e.IdEmpleado, e.NombreEmpleado, e.EmployeeEmail, 
                            e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
                            m.ManagerID, m.ManagerName, m.ManagerEmail,
                            s.RequestType, s.RequestSubtype, s.DateCreated, s.DateFirstSubmitted,
                            s.DaysSinceFirstSubmission, s.CurrentRequestStatus, s.CurrentRequestStatusDate,
                            s.CurrentRequestStatusDesc,
                            d.FechaInicio, d.FechaFin, d.HoraInicio, d.CodigoDePago,
                            d.AmountInHours, d.SymbolicSourceType, d.SymbolicAmountType,
                            d.UnavailableAmountHours, d.OverrideShift, d.CreateOpenShift,
                            d.AutomaticApproval, s.IdSolicitud, d.CommentsNotes, s.Validada
                        FROM Solicitudes s
                        INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                        INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                        ORDER BY s.IdSolicitud";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            // Crear Excel
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Solicitudes");

            // Cabeceras
            worksheet.Cell(1, 1).Value = "Id. del empleado";
            worksheet.Cell(1, 2).Value = "Nombre del empleado";
            worksheet.Cell(1, 3).Value = "Employee Email";
            worksheet.Cell(1, 4).Value = "Current Employee Payrule";
            worksheet.Cell(1, 5).Value = "Current Employee Accrual Profile";
            worksheet.Cell(1, 6).Value = "Manager ID";
            worksheet.Cell(1, 7).Value = "Manager Name";
            worksheet.Cell(1, 8).Value = "Manager Email";
            worksheet.Cell(1, 9).Value = "Request Type";
            worksheet.Cell(1, 10).Value = "Request Subtype";
            worksheet.Cell(1, 11).Value = "Date Created";
            worksheet.Cell(1, 12).Value = "Date First Submitted";
            worksheet.Cell(1, 13).Value = "Days Since First Submission";
            worksheet.Cell(1, 14).Value = "Current Request Status";
            worksheet.Cell(1, 15).Value = "Current Request Status Date";
            worksheet.Cell(1, 16).Value = "Current Request Status Desc";
            worksheet.Cell(1, 17).Value = "Fecha Inicio";
            worksheet.Cell(1, 18).Value = "Fecha Fin";
            worksheet.Cell(1, 19).Value = "Hora Inicio";
            worksheet.Cell(1, 20).Value = "Código de Pago";
            worksheet.Cell(1, 21).Value = "Amount In Hours";
            worksheet.Cell(1, 22).Value = "Symbolic Source Type";
            worksheet.Cell(1, 23).Value = "Symbolic Amount Type";
            worksheet.Cell(1, 24).Value = "Unavailable Amount Hours";
            worksheet.Cell(1, 25).Value = "Override Shift";
            worksheet.Cell(1, 26).Value = "Create Open Shift";
            worksheet.Cell(1, 27).Value = "Automatic Approval";
            worksheet.Cell(1, 28).Value = "Id Solicitud";
            worksheet.Cell(1, 29).Value = "Comments/Notes";
            worksheet.Cell(1, 30).Value = "Validada";

            // Formato cabeceras
            var headerRange = worksheet.Range(1, 1, 1, 30);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;

            // Llenar datos
            int fila = 2;
            while (await reader.ReadAsync())
            {
                worksheet.Cell(fila, 1).Value = reader.GetInt32(0);
                worksheet.Cell(fila, 2).Value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                worksheet.Cell(fila, 3).Value = reader.IsDBNull(2) ? "" : reader.GetString(2);
                worksheet.Cell(fila, 4).Value = reader.IsDBNull(3) ? "" : reader.GetString(3);
                worksheet.Cell(fila, 5).Value = reader.IsDBNull(4) ? "" : reader.GetString(4);
                worksheet.Cell(fila, 6).Value = reader.GetInt32(5);
                worksheet.Cell(fila, 7).Value = reader.IsDBNull(6) ? "" : reader.GetString(6);
                worksheet.Cell(fila, 8).Value = reader.IsDBNull(7) ? "" : reader.GetString(7);
                worksheet.Cell(fila, 9).Value = reader.IsDBNull(8) ? "" : reader.GetString(8);
                worksheet.Cell(fila, 10).Value = reader.IsDBNull(9) ? "" : reader.GetString(9);
                worksheet.Cell(fila, 11).Value = reader.IsDBNull(10) ? "" : reader.GetDateTime(10);
                worksheet.Cell(fila, 12).Value = reader.IsDBNull(11) ? "" : reader.GetDateTime(11);
                worksheet.Cell(fila, 13).Value = reader.IsDBNull(12) ? 0 : reader.GetInt32(12);
                worksheet.Cell(fila, 14).Value = reader.IsDBNull(13) ? "" : reader.GetString(13);
                worksheet.Cell(fila, 15).Value = reader.IsDBNull(14) ? "" : reader.GetDateTime(14);
                worksheet.Cell(fila, 16).Value = reader.IsDBNull(15) ? "" : reader.GetString(15);
                worksheet.Cell(fila, 17).Value = reader.IsDBNull(16) ? "" : reader.GetDateTime(16);
                worksheet.Cell(fila, 18).Value = reader.IsDBNull(17) ? "" : reader.GetDateTime(17);
                worksheet.Cell(fila, 19).Value = reader.IsDBNull(18) ? "" : reader.GetTimeSpan(18).ToString(@"hh\:mm");
                worksheet.Cell(fila, 20).Value = reader.IsDBNull(19) ? "" : reader.GetString(19);
                worksheet.Cell(fila, 21).Value = reader.IsDBNull(20) ? 0 : reader.GetDecimal(20);
                worksheet.Cell(fila, 22).Value = reader.IsDBNull(21) ? "" : reader.GetString(21);
                worksheet.Cell(fila, 23).Value = reader.IsDBNull(22) ? "" : reader.GetString(22);
                worksheet.Cell(fila, 24).Value = reader.IsDBNull(23) ? 0 : reader.GetDecimal(23);
                worksheet.Cell(fila, 25).Value = reader.IsDBNull(24) ? "No" : (reader.GetBoolean(24) ? "Yes" : "No");
                worksheet.Cell(fila, 26).Value = reader.IsDBNull(25) ? "No" : (reader.GetBoolean(25) ? "Yes" : "No");
                worksheet.Cell(fila, 27).Value = reader.IsDBNull(26) ? "No" : (reader.GetBoolean(26) ? "Yes" : "No");
                worksheet.Cell(fila, 28).Value = reader.GetInt32(27);
                worksheet.Cell(fila, 29).Value = reader.IsDBNull(28) ? "" : reader.GetString(28);
                worksheet.Cell(fila, 30).Value = reader.IsDBNull(29) ? "No" : (reader.GetBoolean(29) ? "Yes" : "No");
                fila++;
            }

            // Auto ajustar columnas
            worksheet.Columns().AdjustToContents();

            // Guardar en stream
            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        /// <summary>
        /// Genera un archivo Excel solo con solicitudes validadas (19 campos)
        /// </summary>
        public async Task<MemoryStream> ExportarSolicitudesValidadasAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"SELECT 
                            e.IdEmpleado, e.NombreEmpleado, e.EmployeeEmail, 
                            e.CurrentEmployeePayrule,
                            m.ManagerID, m.ManagerName, m.ManagerEmail,
                            s.RequestSubtype, s.DateCreated, s.DateFirstSubmitted,
                            s.CurrentRequestStatus, s.CurrentRequestStatusDate,
                            d.FechaInicio, d.FechaFin, d.CodigoDePago,
                            d.AmountInHours, s.IdSolicitud, d.CommentsNotes, s.Validada
                        FROM Solicitudes s
                        INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                        INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                        WHERE s.Validada = 1
                        ORDER BY s.IdSolicitud";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Solicitudes Validadas");

            // Cabeceras para solicitudes validadas
            worksheet.Cell(1, 1).Value = "Id. del empleado";
            worksheet.Cell(1, 2).Value = "Nombre empleado";
            worksheet.Cell(1, 3).Value = "Employee E-mail";
            worksheet.Cell(1, 4).Value = "Current Employee Payrule";
            worksheet.Cell(1, 5).Value = "Current Manager ID";
            worksheet.Cell(1, 6).Value = "Current Manager Name";
            worksheet.Cell(1, 7).Value = "Current Manager E-mail";
            worksheet.Cell(1, 8).Value = "Request Subtype";
            worksheet.Cell(1, 9).Value = "Date Created";
            worksheet.Cell(1, 10).Value = "Date First Submitted";
            worksheet.Cell(1, 11).Value = "Current Request Status";
            worksheet.Cell(1, 12).Value = "Current Request Status Date";
            worksheet.Cell(1, 13).Value = "Fecha inicio";
            worksheet.Cell(1, 14).Value = "Fecha fin";
            worksheet.Cell(1, 15).Value = "Código de pago";
            worksheet.Cell(1, 16).Value = "Amount In Hours";
            worksheet.Cell(1, 17).Value = "Id. de solicitud";
            worksheet.Cell(1, 18).Value = "Comments/Notes";
            worksheet.Cell(1, 19).Value = "Validado";

            var headerRange = worksheet.Range(1, 1, 1, 19);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightGreen;

            int fila = 2;
            while (await reader.ReadAsync())
            {
                worksheet.Cell(fila, 1).Value = reader.GetInt32(0);
                worksheet.Cell(fila, 2).Value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                worksheet.Cell(fila, 3).Value = reader.IsDBNull(2) ? "" : reader.GetString(2);
                worksheet.Cell(fila, 4).Value = reader.IsDBNull(3) ? "" : reader.GetString(3);
                worksheet.Cell(fila, 5).Value = reader.GetInt32(4);
                worksheet.Cell(fila, 6).Value = reader.IsDBNull(5) ? "" : reader.GetString(5);
                worksheet.Cell(fila, 7).Value = reader.IsDBNull(6) ? "" : reader.GetString(6);
                worksheet.Cell(fila, 8).Value = reader.IsDBNull(7) ? "" : reader.GetString(7);
                worksheet.Cell(fila, 9).Value = reader.IsDBNull(8) ? "" : reader.GetDateTime(8);
                worksheet.Cell(fila, 10).Value = reader.IsDBNull(9) ? "" : reader.GetDateTime(9);
                worksheet.Cell(fila, 11).Value = reader.IsDBNull(10) ? "" : reader.GetString(10);
                worksheet.Cell(fila, 12).Value = reader.IsDBNull(11) ? "" : reader.GetDateTime(11);
                worksheet.Cell(fila, 13).Value = reader.IsDBNull(12) ? "" : reader.GetDateTime(12);
                worksheet.Cell(fila, 14).Value = reader.IsDBNull(13) ? "" : reader.GetDateTime(13);
                worksheet.Cell(fila, 15).Value = reader.IsDBNull(14) ? "" : reader.GetString(14);
                worksheet.Cell(fila, 16).Value = reader.IsDBNull(15) ? 0 : reader.GetDecimal(15);
                worksheet.Cell(fila, 17).Value = reader.GetInt32(16);
                worksheet.Cell(fila, 18).Value = reader.IsDBNull(17) ? "" : reader.GetString(17);
                worksheet.Cell(fila, 19).Value = reader.IsDBNull(18) ? "No" : (reader.GetBoolean(18) ? "Sí" : "No");
                fila++;
            }

            worksheet.Columns().AdjustToContents();

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        /// <summary>
        /// Genera un archivo Excel solo con solicitudes con errores (Validada = false) - 29 campos
        /// </summary>
        public async Task<MemoryStream> ExportarSolicitudesConErroresAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"SELECT 
                            e.IdEmpleado, e.NombreEmpleado, e.EmployeeEmail, 
                            e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
                            m.ManagerID, m.ManagerName, m.ManagerEmail,
                            s.RequestType, s.RequestSubtype, s.DateCreated, s.DateFirstSubmitted,
                            s.DaysSinceFirstSubmission, s.CurrentRequestStatus, s.CurrentRequestStatusDate,
                            s.CurrentRequestStatusDesc,
                            d.FechaInicio, d.FechaFin, d.HoraInicio, d.CodigoDePago,
                            d.AmountInHours, d.SymbolicSourceType, d.SymbolicAmountType,
                            d.UnavailableAmountHours, d.OverrideShift, d.CreateOpenShift,
                            d.AutomaticApproval, s.IdSolicitud, d.CommentsNotes
                        FROM Solicitudes s
                        INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                        INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                        WHERE s.Validada = 0
                        ORDER BY s.IdSolicitud";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Solicitudes Errores");

            // Cabeceras
            worksheet.Cell(1, 1).Value = "Id. del empleado";
            worksheet.Cell(1, 2).Value = "Nombre del empleado";
            worksheet.Cell(1, 3).Value = "Employee Email";
            worksheet.Cell(1, 4).Value = "Current Employee Payrule";
            worksheet.Cell(1, 5).Value = "Current Employee Accrual Profile";
            worksheet.Cell(1, 6).Value = "Manager ID";
            worksheet.Cell(1, 7).Value = "Manager Name";
            worksheet.Cell(1, 8).Value = "Manager Email";
            worksheet.Cell(1, 9).Value = "Request Type";
            worksheet.Cell(1, 10).Value = "Request Subtype";
            worksheet.Cell(1, 11).Value = "Date Created";
            worksheet.Cell(1, 12).Value = "Date First Submitted";
            worksheet.Cell(1, 13).Value = "Days Since First Submission";
            worksheet.Cell(1, 14).Value = "Current Request Status";
            worksheet.Cell(1, 15).Value = "Current Request Status Date";
            worksheet.Cell(1, 16).Value = "Current Request Status Desc";
            worksheet.Cell(1, 17).Value = "Fecha Inicio";
            worksheet.Cell(1, 18).Value = "Fecha Fin";
            worksheet.Cell(1, 19).Value = "Hora Inicio";
            worksheet.Cell(1, 20).Value = "Código de Pago";
            worksheet.Cell(1, 21).Value = "Amount In Hours";
            worksheet.Cell(1, 22).Value = "Symbolic Source Type";
            worksheet.Cell(1, 23).Value = "Symbolic Amount Type";
            worksheet.Cell(1, 24).Value = "Unavailable Amount Hours";
            worksheet.Cell(1, 25).Value = "Override Shift";
            worksheet.Cell(1, 26).Value = "Create Open Shift";
            worksheet.Cell(1, 27).Value = "Automatic Approval";
            worksheet.Cell(1, 28).Value = "Id Solicitud";
            worksheet.Cell(1, 29).Value = "Comments/Notes";

            var headerRange = worksheet.Range(1, 1, 1, 29);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.Salmon;

            int fila = 2;
            while (await reader.ReadAsync())
            {
                worksheet.Cell(fila, 1).Value = reader.GetInt32(0);
                worksheet.Cell(fila, 2).Value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                worksheet.Cell(fila, 3).Value = reader.IsDBNull(2) ? "" : reader.GetString(2);
                worksheet.Cell(fila, 4).Value = reader.IsDBNull(3) ? "" : reader.GetString(3);
                worksheet.Cell(fila, 5).Value = reader.IsDBNull(4) ? "" : reader.GetString(4);
                worksheet.Cell(fila, 6).Value = reader.GetInt32(5);
                worksheet.Cell(fila, 7).Value = reader.IsDBNull(6) ? "" : reader.GetString(6);
                worksheet.Cell(fila, 8).Value = reader.IsDBNull(7) ? "" : reader.GetString(7);
                worksheet.Cell(fila, 9).Value = reader.IsDBNull(8) ? "" : reader.GetString(8);
                worksheet.Cell(fila, 10).Value = reader.IsDBNull(9) ? "" : reader.GetString(9);
                worksheet.Cell(fila, 11).Value = reader.IsDBNull(10) ? "" : reader.GetDateTime(10);
                worksheet.Cell(fila, 12).Value = reader.IsDBNull(11) ? "" : reader.GetDateTime(11);
                worksheet.Cell(fila, 13).Value = reader.IsDBNull(12) ? 0 : reader.GetInt32(12);
                worksheet.Cell(fila, 14).Value = reader.IsDBNull(13) ? "" : reader.GetString(13);
                worksheet.Cell(fila, 15).Value = reader.IsDBNull(14) ? "" : reader.GetDateTime(14);
                worksheet.Cell(fila, 16).Value = reader.IsDBNull(15) ? "" : reader.GetString(15);
                worksheet.Cell(fila, 17).Value = reader.IsDBNull(16) ? "" : reader.GetDateTime(16);
                worksheet.Cell(fila, 18).Value = reader.IsDBNull(17) ? "" : reader.GetDateTime(17);
                worksheet.Cell(fila, 19).Value = reader.IsDBNull(18) ? "" : reader.GetTimeSpan(18).ToString(@"hh\:mm");
                worksheet.Cell(fila, 20).Value = reader.IsDBNull(19) ? "" : reader.GetString(19);
                worksheet.Cell(fila, 21).Value = reader.IsDBNull(20) ? 0 : reader.GetDecimal(20);
                worksheet.Cell(fila, 22).Value = reader.IsDBNull(21) ? "" : reader.GetString(21);
                worksheet.Cell(fila, 23).Value = reader.IsDBNull(22) ? "" : reader.GetString(22);
                worksheet.Cell(fila, 24).Value = reader.IsDBNull(23) ? 0 : reader.GetDecimal(23);
                worksheet.Cell(fila, 25).Value = reader.IsDBNull(24) ? "No" : (reader.GetBoolean(24) ? "Yes" : "No");
                worksheet.Cell(fila, 26).Value = reader.IsDBNull(25) ? "No" : (reader.GetBoolean(25) ? "Yes" : "No");
                worksheet.Cell(fila, 27).Value = reader.IsDBNull(26) ? "No" : (reader.GetBoolean(26) ? "Yes" : "No");
                worksheet.Cell(fila, 28).Value = reader.GetInt32(27);
                worksheet.Cell(fila, 29).Value = reader.IsDBNull(28) ? "" : reader.GetString(28);
                fila++;
            }

            worksheet.Columns().AdjustToContents();

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }
    }
}
