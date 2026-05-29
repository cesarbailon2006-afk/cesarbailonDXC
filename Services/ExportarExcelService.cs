using ClosedXML.Excel;
using MySqlConnector;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Services
{
    /// <summary>
    /// Genera ficheros Excel (.xlsx via ClosedXML) a partir de los datos
    /// persistidos en Azure SQL. Lo usa la pantalla de Historico para
    /// descargar listados filtrados (todas las solicitudes, validadas,
    /// pendientes, por manager, etc.) con un layout consistente.
    /// </summary>
    public class ExportarExcelService
    {
        private readonly DbConnection _db;

        public ExportarExcelService(DbConnection db)
        {
            _db = db;
        }

        //Auxiliares  -- Porque teniamos 4 metodos que usaban todos lo mismo asi el codigo es mas eficiente

        // Cabeceras en español + 2 columnas extra: Errores detectados / Que corregir.
        // Solo se usa en la exportacion de erroneas para que el manager pueda
        // leer y corregir directamente en Excel siguiendo la sugerencia de la IA.
        private void AñadirCabecerasEspanolErrores(IXLWorksheet worksheet)
        {
            string[] cabeceras = {
                "ID Empleado", "Nombre Empleado", "Email Empleado",
                "Regla de Nomina Actual", "Perfil de Devengo Actual",
                "ID Manager", "Nombre Manager", "Email Manager", "Tipo Solicitud",
                "Subtipo", "Fecha Creacion", "Fecha Primer Envio",
                "Dias Desde Primer Envio", "Estado Actual",
                "Fecha Estado Actual", "Descripcion Estado",
                "Fecha Inicio", "Fecha Fin", "Hora Inicio", "Codigo de Pago",
                "Cantidad de Horas", "Tipo Origen Simbolico", "Tipo Cantidad Simbolica",
                "Horas No Disponibles", "Cambio de Turno", "Crear Turno Abierto",
                "Aprobacion Automatica", "ID Solicitud", "Comentarios/Notas",
                "Errores detectados", "Que corregir"
            };

            for (int i = 0; i < cabeceras.Length; i++)
            {
                worksheet.Cell(1, i + 1).Value = cabeceras[i];
            }

            var headerRange = worksheet.Range(1, 1, 1, cabeceras.Length);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightSalmon;

            // Destacar las dos ultimas columnas (las que ayudan a corregir).
            var ayudaRange = worksheet.Range(1, cabeceras.Length - 1, 1, cabeceras.Length);
            ayudaRange.Style.Fill.BackgroundColor = XLColor.Orange;
            ayudaRange.Style.Font.FontColor = XLColor.White;
        }

        // Construye el texto que pone "Manager: poner 'Osman Lira' (94% confianza)".
        // Es lo que aparece en la columna "Que corregir" del Excel.
        private static string FormatearSugerencia(ValidationError err)
        {
            var sug = err.Sugerencia?.Sugerencia;
            if (sug == null)
            {
                // No hay sugerencia automatica. Devolvemos la explicacion para
                // que al menos el manager entienda por que esta mal.
                return string.IsNullOrWhiteSpace(err.Sugerencia?.Explicacion)
                    ? string.Empty
                    : err.Sugerencia!.Explicacion;
            }

            string nombreCampo = err.Tabla switch
            {
                "Managers" => "Manager",
                "Empleados" => "Empleado",
                "SubtiposValidos" => "Subtipo",
                "CodigosDePago" => "Codigo de Pago",
                _ => sug.Campo ?? "Campo"
            };

            int confianzaPct = (int)System.Math.Round(sug.Confianza * 100);
            string actual = string.IsNullOrWhiteSpace(err.ValorActual) ? "(vacio)" : err.ValorActual;

            return $"{nombreCampo}: cambiar '{actual}' por '{sug.ValorPropuesto}' ({confianzaPct}% confianza)";
        }

        //Añade los titulos a la tabala
        private void AñadirCabeceras(IXLWorksheet worksheet)
        {
            // Array de Cabeceras
            string[] cabeceras = {
                "Id. del empleado", "Nombre del empleado", "Employee Email",
                "Current Employee Payrule", "Current Employee Accrual Profile",
                "Manager ID", "Manager Name", "Manager Email", "Request Type",
                "Request Subtype", "Date Created", "Date First Submitted",
                "Days Since First Submission", "Current Request Status",
                "Current Request Status Date", "Current Request Status Desc",
                "Fecha Inicio", "Fecha Fin", "Hora Inicio", "Código de Pago",
                "Amount In Hours", "Symbolic Source Type", "Symbolic Amount Type",
                "Unavailable Amount Hours", "Override Shift", "Create Open Shift",
                "Automatic Approval", "Id Solicitud", "Comments/Notes"
            };

            for (int i = 0; i < cabeceras.Length; i++)
            {
                worksheet.Cell(1, i + 1).Value = cabeceras[i];
            }

            var headerRange = worksheet.Range(1, 1, 1, cabeceras.Length);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;
        }

        //añade los datos a la tabla
        private async Task LlenarFilasAsync(IXLWorksheet worksheet, MySqlDataReader reader)
        {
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

                // Lee el texto del Subtipo desde la tabla SubtiposValidos
                worksheet.Cell(fila, 10).Value = reader.IsDBNull(9) ? "" : reader.GetString(9);

                worksheet.Cell(fila, 11).Value = reader.IsDBNull(10) ? "" : reader.GetDateTime(10);
                worksheet.Cell(fila, 12).Value = reader.IsDBNull(11) ? "" : reader.GetDateTime(11);
                worksheet.Cell(fila, 13).Value = reader.IsDBNull(12) ? 0 : reader.GetInt32(12);

                // Estos leerán el texto de los LEFT JOIN sin problema
                worksheet.Cell(fila, 14).Value = reader.IsDBNull(13) ? "" : reader.GetString(13);

                worksheet.Cell(fila, 15).Value = reader.IsDBNull(14) ? "" : reader.GetDateTime(14);
                worksheet.Cell(fila, 16).Value = reader.IsDBNull(15) ? "" : reader.GetString(15);
                worksheet.Cell(fila, 17).Value = reader.IsDBNull(16) ? "" : reader.GetDateTime(16);
                worksheet.Cell(fila, 18).Value = reader.IsDBNull(17) ? "" : reader.GetDateTime(17);
                worksheet.Cell(fila, 19).Value = reader.IsDBNull(18) ? "" : reader.GetTimeSpan(18).ToString(@"hh\:mm");

                // Este leerá el texto del Código de Pago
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
        }

        //comun para todas las consultas de extraccion
        private string GetSqlBase()
        {
            // ACTUALIZADO CON LEFT JOIN Y ALIAS PARA EL SUBTIPO
            return @"SELECT 
                        e.IdEmpleado, e.NombreEmpleado, e.EmployeeEmail, 
                        e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
                        m.ManagerID, m.ManagerName, m.ManagerEmail,
                        s.RequestType, sv.Codigo AS RequestSubtype, s.DateCreated, s.DateFirstSubmitted,
                        s.DaysSinceFirstSubmission, 
                        cre.Nombre AS CurrentRequestStatus, s.CurrentRequestStatusDate,
                        s.CurrentRequestStatusDesc,
                        d.FechaInicio, d.FechaFin, d.HoraInicio, 
                        cp.Codigo AS CodigoDePago,
                        d.AmountInHours, d.SymbolicSourceType, d.SymbolicAmountType,
                        d.UnavailableAmountHours, d.OverrideShift, d.CreateOpenShift,
                        d.AutomaticApproval, s.IdSolicitud, d.CommentsNotes, s.Validada
                    FROM Solicitudes s
                    INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                    INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                    LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud 
                    LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
                    LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago 
                    LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo ";
        }

        // Metodos para Exportar

        // Exportación de Histórico (filtrado por ID)
        public async Task<MemoryStream> ExportarHistoricoExcelAsync(List<int> idsSolicitudes)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Histórico");
            AñadirCabeceras(worksheet);

            // si la vista esta vacía, devuelve  solo  cabeceras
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

            var idsString = string.Join(",", idsSolicitudes);

            //coge el sql del auxiliar + el where
            var sql = GetSqlBase() + $" WHERE s.IdSolicitud IN ({idsString}) ORDER BY s.IdSolicitud";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            await LlenarFilasAsync(worksheet, reader);

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        public async Task<MemoryStream> ExportarExcelAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Exporta TODO sin filtros
            var sql = GetSqlBase() + " ORDER BY s.IdSolicitud";
            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Todas_Solicitudes");

            AñadirCabeceras(worksheet);
            await LlenarFilasAsync(worksheet, reader);

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        
        public async Task<MemoryStream> ExportarSolicitudesValidadasAsync(List<int> idsValidas)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Validadas");
            AñadirCabeceras(worksheet);

            // Si la lista está vacía (no hay solicitudes válidas), devolvemos el Excel solo con las cabeceras
            if (idsValidas == null || !idsValidas.Any())
            {
                worksheet.Columns().AdjustToContents();
                var emptyStream = new MemoryStream();
                workbook.SaveAs(emptyStream);
                emptyStream.Position = 0;
                return emptyStream;
            }

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Filtramos la consulta usando exactamente los IDs que pasaron la validación en el controlador
            var idsString = string.Join(",", idsValidas);
            var sql = GetSqlBase() + $" WHERE s.IdSolicitud IN ({idsString}) ORDER BY s.IdSolicitud";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            await LlenarFilasAsync(worksheet, reader);

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        // ORIGINAL: Excel de erroneas en formato Kronos (cabeceras en ingles).
        // Mismo layout que el Excel de entrada para que se pueda re-subir tras
        // las correcciones manuales. Sin columnas de IA.
        public async Task<MemoryStream> ExportarSolicitudesConErroresAsync(List<int> idsConErrores)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Con_Errores");
            AñadirCabeceras(worksheet);

            if (idsConErrores == null || !idsConErrores.Any())
            {
                worksheet.Columns().AdjustToContents();
                var emptyStream = new MemoryStream();
                workbook.SaveAs(emptyStream);
                emptyStream.Position = 0;
                return emptyStream;
            }

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var idsString = string.Join(",", idsConErrores);
            var sql = GetSqlBase() + $" WHERE s.IdSolicitud IN ({idsString}) ORDER BY s.IdSolicitud";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            await LlenarFilasAsync(worksheet, reader);

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        // NUEVO: Excel de erroneas en ESPAÑOL + 2 columnas extra:
        //   "Errores detectados" -> resumen de las reglas violadas en la fila.
        //   "Que corregir"       -> sugerencia de la IA (ej. "Manager: cambiar
        //                          'Osman Lir' por 'Osman Lira' (94% confianza)").
        // Pensado para que el manager corrija a mano en Excel sin tener que
        // mirar la web. NO es re-subible por la diferencia de cabeceras.
        public async Task<MemoryStream> ExportarSolicitudesConErroresIAAsync(
            List<int> idsConErrores,
            Dictionary<int, List<ValidationError>>? erroresPorSolicitud = null)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Con_Errores_IA");
            AñadirCabecerasEspanolErrores(worksheet);

            if (idsConErrores == null || !idsConErrores.Any())
            {
                worksheet.Columns().AdjustToContents();
                var emptyStream = new MemoryStream();
                workbook.SaveAs(emptyStream);
                emptyStream.Position = 0;
                return emptyStream;
            }

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var idsString = string.Join(",", idsConErrores);
            var sql = GetSqlBase() + $" WHERE s.IdSolicitud IN ({idsString}) ORDER BY s.IdSolicitud";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            await LlenarFilasConErroresAsync(worksheet, reader, erroresPorSolicitud);

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        // Variante de LlenarFilasAsync que ademas escribe las 2 columnas extra
        // (Errores detectados / Que corregir). El IdSolicitud va en la columna 28
        // (segun el SELECT de GetSqlBase, posicion zero-based 27).
        private async Task LlenarFilasConErroresAsync(
            IXLWorksheet worksheet,
            MySqlDataReader reader,
            Dictionary<int, List<ValidationError>>? erroresPorSolicitud)
        {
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
                worksheet.Cell(fila, 25).Value = reader.IsDBNull(24) ? "No" : (reader.GetBoolean(24) ? "Si" : "No");
                worksheet.Cell(fila, 26).Value = reader.IsDBNull(25) ? "No" : (reader.GetBoolean(25) ? "Si" : "No");
                worksheet.Cell(fila, 27).Value = reader.IsDBNull(26) ? "No" : (reader.GetBoolean(26) ? "Si" : "No");

                int idSolicitud = reader.GetInt32(27);
                worksheet.Cell(fila, 28).Value = idSolicitud;
                worksheet.Cell(fila, 29).Value = reader.IsDBNull(28) ? "" : reader.GetString(28);

                // Columnas 30 y 31: solo si nos pasaron el diccionario de errores.
                if (erroresPorSolicitud != null
                    && erroresPorSolicitud.TryGetValue(idSolicitud, out var errores)
                    && errores.Any())
                {
                    var descripciones = errores
                        .Select(e => string.IsNullOrWhiteSpace(e.Descripcion) ? e.Codigo : e.Descripcion)
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Distinct()
                        .ToList();
                    worksheet.Cell(fila, 30).Value = string.Join("\n", descripciones);

                    var sugerencias = errores
                        .Select(FormatearSugerencia)
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Distinct()
                        .ToList();
                    worksheet.Cell(fila, 31).Value = sugerencias.Any()
                        ? string.Join("\n", sugerencias)
                        : "Sin sugerencia automatica. Revisar manualmente.";

                    worksheet.Cell(fila, 30).Style.Alignment.WrapText = true;
                    worksheet.Cell(fila, 31).Style.Alignment.WrapText = true;
                }

                fila++;
            }

            worksheet.Columns().AdjustToContents();
            // Limitamos el ancho de las 2 columnas finales para que no exploten.
            worksheet.Column(30).Width = System.Math.Min(worksheet.Column(30).Width, 50);
            worksheet.Column(31).Width = System.Math.Min(worksheet.Column(31).Width, 60);
        }
    }
}