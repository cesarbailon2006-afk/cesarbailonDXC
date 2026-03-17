using Microsoft.AspNetCore.Mvc;
using ClosedXML.Excel;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Linq;
namespace ProyectoExcel.Services
{
    public class ExcelReaderService
    {
        public (List<Empleado>, List<Manager>, List<Solicitud>) LeerArchivoExcelRelacional(string rutaArchivo)
        {
            // Usamos diccionarios para no duplicar Empleados ni Managers en memoria
            var dicEmpleados = new Dictionary<int, Empleado>();
            var dicManagers = new Dictionary<int, Manager>();
            var listaSolicitudes = new List<Solicitud>();

            using (var workbook = new XLWorkbook(rutaArchivo))
            {
                var worksheet = workbook.Worksheet(1);

                // 1. Buscar la fila de cabeceras dinámicamente
                var headerRow = worksheet.RowsUsed().FirstOrDefault(row =>
                    row.Cell(1).GetString().Contains("Id. del empleado") ||
                    row.Cell(1).GetString().Contains("Id."));

                if (headerRow == null) throw new Exception("Cabecera no encontrada");
                //coge el n fila de la cabecera (suma 1 porque empieza en la siguiente)
                int startRowNumber = headerRow.RowNumber() + 1;
                //coge el numero de la ultima fila con datos
                int lastRowNumber = worksheet.LastRowUsed().RowNumber();

                // 2. Iterar sobre las filas de datos
                for (int i = startRowNumber; i <= lastRowNumber; i++)
                {
                    var row = worksheet.Row(i);
                    if (row.IsEmpty()) continue;

                    // LECTURA DE DATOS BÁSICOS 
                    // Parseamos los IDs principales
                    int.TryParse(row.Cell(1).GetString(), out int idEmpleado);
                    int.TryParse(row.Cell(6).GetString(), out int idManager);
                    int.TryParse(row.Cell(28).GetString(), out int idSolicitud);

                    if (idEmpleado == 0 || idSolicitud == 0) continue; // Saltar filas inválidas

                    // ---- 1. GESTIONAR EMPLEADO ----
                    if (!dicEmpleados.TryGetValue(idEmpleado, out Empleado empleado))
                    {
                        empleado = new Empleado
                        {
                            IdEmpleado = idEmpleado,
                            NombreEmpleado = row.Cell(2).GetString(),
                            EmployeeEmail = row.Cell(3).GetString(),
                            CurrentEmployeePayrule = row.Cell(4).GetString(),
                            CurrentEmployeeAccrualProfile = row.Cell(5).GetString(),
                            Solicitudes = new List<Solicitud>()
                        };
                        dicEmpleados.Add(idEmpleado, empleado);
                    }

                    // ---- 2. GESTIONAR MANAGER ----
                    if (!dicManagers.TryGetValue(idManager, out Manager manager))
                    {
                        manager = new Manager
                        {
                            ManagerID = idManager,
                            ManagerName = row.Cell(7).GetString(),
                            ManagerEmail = row.Cell(8).GetString(),
                            Solicitudes = new List<Solicitud>()
                        };
                        dicManagers.Add(idManager, manager);
                    }

                    // ---- 3. CREAR SOLICITUD ----
                    var solicitud = new Solicitud
                    {
                        IdSolicitud = idSolicitud,
                        IdEmpleado = idEmpleado,
                        ManagerID = idManager,
                        RequestType = row.Cell(9).GetString(),
                        RequestSubtype = row.Cell(10).GetString(),
                        DateCreated = ParseDate(row.Cell(11)),
                        DateFirstSubmitted = ParseDate(row.Cell(12)),
                        DaysSinceFirstSubmission = ParseInt(row.Cell(13)),
                        CurrentRequestStatus = row.Cell(14).GetString(),
                        CurrentRequestStatusDate = ParseDate(row.Cell(15)),
                        CurrentRequestStatusDesc = row.Cell(16).GetString(),

                        // Asignar referencias de navegación
                        Empleado = empleado,
                        Manager = manager
                    };

                    // ---- 4. CREAR DETALLE DE SOLICITUD ----
                    solicitud.detalles = new DetalleSolicitud
                    {
                        IdSolicitud = idSolicitud,
                        FechaInicio = ParseDate(row.Cell(17)),
                        FechaFin = ParseDate(row.Cell(18)),
                        HoraInicio = ParseTime(row.Cell(19)),
                        CodigoDePago = row.Cell(20).GetString(),
                        AmountInHours = ParseDecimal(row.Cell(21)),
                        SymbolicSourceType = row.Cell(22).GetString(),
                        SymbolicAmountType = row.Cell(23).GetString(),
                        UnavailableAmountHours = ParseDecimal(row.Cell(24)),
                        OverrideShift = ParseBool(row.Cell(25)),
                        CreateOpenShift = ParseBool(row.Cell(26)),
                        AutomaticApproval = ParseBool(row.Cell(27)),
                        CommentsNotes = row.Cell(29).GetString(),
                        Solicitud = solicitud
                    };

                    // Añadir a las listas/colecciones
                    empleado.Solicitudes.Add(solicitud);
                    manager.Solicitudes.Add(solicitud);
                    listaSolicitudes.Add(solicitud);
                }
            }

            // Devolvemos las listas procesadas listas para usar con Entity Framework o tu capa de DAO
            return (dicEmpleados.Values.ToList(), dicManagers.Values.ToList(), listaSolicitudes);
        }

        // --- MÉTODOS AUXILIARES PARA PARSEAR CELDAS DE CLOSEDXML ---

        private DateTime ParseDate(IXLCell cell) => cell.TryGetValue<DateTime>(out var date) ? date : default;

        private int ParseInt(IXLCell cell) => cell.TryGetValue<int>(out var num) ? num : 0;

        private decimal ParseDecimal(IXLCell cell) => cell.TryGetValue<decimal>(out var num) ? num : 0m;

        private bool ParseBool(IXLCell cell)
        {
            var text = cell.GetString().Trim().ToLower();
            return text == "yes" || text == "true" || text == "1" || text == "sí" || text == "si";
        }

        private TimeSpan ParseTime(IXLCell cell)
        {
            var text = cell.GetString();
            if (DateTime.TryParse(text, out DateTime tempDate))
            {
                return tempDate.TimeOfDay; // Extrae solo la hora si viene en formato "3:00 PM"
            }
            return TimeSpan.Zero;
        }
    }
}
