using ExcelDataReader;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace ProyectoExcel.Services
{
    public class ExcelReaderService
    {
        private readonly SolicitudValidationService _validationService;

        public ExcelReaderService(SolicitudValidationService validationService = null)
        {
            // Si no se proporciona el servicio, se crea una instancia por defecto
            _validationService = validationService ?? new SolicitudValidationService();
        }

        public (List<Empleado>, List<Manager>, List<Solicitud>) LeerArchivoExcelRelacional(string rutaArchivo)
        {
            var dicEmpleados = new Dictionary<int, Empleado>();
            var dicManagers = new Dictionary<int, Manager>();
            var listaSolicitudes = new List<Solicitud>();

            // para poder leer archivos .xls
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

            using (var stream = File.Open(rutaArchivo, FileMode.Open, FileAccess.Read))
            {
                // CreateReader detecta automáticamente si el archivo es .xls o .xlsx
                using (var reader = ExcelReaderFactory.CreateReader(stream))
                {
                    // Convertimos todo a un DataSet para iterarlo fácilmente
                    var result = reader.AsDataSet();
                    var dataTable = result.Tables[0]; // Nos quedamos con la primera hoja

                    // Busca la fila de cabeceras dinámicamente
                    int headerRowIndex = -1;
                    for (int i = 0; i < dataTable.Rows.Count; i++)
                    {
                        var primerValor = dataTable.Rows[i][0]?.ToString();
                        if (primerValor != null && (primerValor.Contains("Id. del empleado") || primerValor.Contains("Id.")))
                        {
                            headerRowIndex = i;
                            break;
                        }
                    }

                    if (headerRowIndex == -1) throw new Exception("Cabecera de datos no encontrada en el documento Excel.");

                    //Iterar sobre las filas de datos 
                    for (int i = headerRowIndex + 1; i < dataTable.Rows.Count; i++)
                    {
                        var row = dataTable.Rows[i];

                        // Evitar procesar filas completamente vacías
                        if (row.IsNull(0) || string.IsNullOrWhiteSpace(row[0].ToString())) continue;

                        // LECTURA DE DATOS BÁSICOS 
                        // En ExcelDataReader las columnas empiezan en 0 (A=0, B=1, C=2...)
                        int.TryParse(row[0].ToString(), out int idEmpleado);     
                        int.TryParse(row[5].ToString(), out int idManager);      
                        int.TryParse(row[27].ToString(), out int idSolicitud);    

                        if (idEmpleado == 0 || idSolicitud == 0) continue;

                        //  1. GESTIONAR EMPLEADO 
                        if (!dicEmpleados.TryGetValue(idEmpleado, out Empleado empleado))
                        {
                            empleado = new Empleado
                            {
                                IdEmpleado = idEmpleado,
                                NombreEmpleado = row[1]?.ToString(),
                                EmployeeEmail = row[2]?.ToString(),
                                CurrentEmployeePayrule = row[3]?.ToString(),
                                CurrentEmployeeAccrualProfile = row[4]?.ToString(),
                                Solicitudes = new List<Solicitud>()
                            };
                            dicEmpleados.Add(idEmpleado, empleado);
                        }

                        // 2. GESTIONAR MANAGER 
                        if (!dicManagers.TryGetValue(idManager, out Manager manager))
                        {
                            manager = new Manager
                            {
                                ManagerID = idManager,
                                ManagerName = row[6]?.ToString(),
                                ManagerEmail = row[7]?.ToString(),
                                Solicitudes = new List<Solicitud>()
                            };
                            dicManagers.Add(idManager, manager);
                        }

                        // 3. CREAR SOLICITUD 
                        var solicitud = new Solicitud
                        {
                            IdSolicitud = idSolicitud,
                            IdEmpleado = idEmpleado,
                            ManagerID = idManager,

                            RequestType = row[8]?.ToString(),
                            RequestSubtype = row[9]?.ToString(),
                            DateCreated = ParseDate(row[10]),
                            DateFirstSubmitted = ParseDate(row[11]),
                            DaysSinceFirstSubmission = ParseInt(row[12]),
                            CurrentRequestStatus = row[13]?.ToString(),
                            CurrentRequestStatusDate = ParseDate(row[14]),
                            CurrentRequestStatusDesc = row[15]?.ToString(),
                            Validada = false,

                            Empleado = empleado,
                            Manager = manager

                        };

                        // VALIDAR solicitud según reglas de negocio
                        // Ahora solo se marca como no válida si tiene ERRORES BLOQUEANTES
                        // Los warnings (como Current Request Status != APPROVED) NO bloquean la solicitud
                        var validacion = _validationService.ValidarSolicitud(solicitud);

                        if (validacion.EsValida)
                        {
                            // Sin errores bloqueantes → Validada = true (puede tener warnings)
                            solicitud.Validada = true;
                        }
                        else
                        {
                            // Con errores bloqueantes → Validada = false
                            solicitud.Validada = false;
                        }

                        // 4. CREAR DETALLE DE SOLICITUD
                        solicitud.detalles = new DetalleSolicitud
                        {
                            IdSolicitud= idSolicitud,
                            FechaInicio = ParseDate(row[16]),
                            FechaFin = ParseDate(row[17]),
                            HoraInicio = ParseTime(row[18]),
                            CodigoDePago = row[19]?.ToString(),
                            AmountInHours = ParseDecimal(row[20]),
                            SymbolicSourceType = row[21]?.ToString(),
                            SymbolicAmountType = row[22]?.ToString(),
                            UnavailableAmountHours = ParseDecimal(row[23]),
                            OverrideShift = ParseBool(row[24]),
                            CreateOpenShift = ParseBool(row[25]),
                            AutomaticApproval = ParseBool(row[26]),
                            CommentsNotes = row[28]?.ToString()
                        };

                        // Añadir a las listas
                        empleado.Solicitudes.Add(solicitud);
                        manager.Solicitudes.Add(solicitud);
                        listaSolicitudes.Add(solicitud);
                    }
                }
            }

            return (dicEmpleados.Values.ToList(), dicManagers.Values.ToList(), listaSolicitudes);
        }

        // MÉTODOS AUXILIARES 

        private DateTime ParseDate(object cell)
        {
            if (cell == null || cell == DBNull.Value) return default;
            if (cell is DateTime date) return date;
            if (DateTime.TryParse(cell.ToString(), out DateTime parsedDate)) return parsedDate;
            return default;
        }

        private int ParseInt(object cell)
        {
            if (cell == null || cell == DBNull.Value) return 0;
            if (int.TryParse(cell.ToString(), out int num)) return num;
            return 0;
        }

        private decimal ParseDecimal(object cell)
        {
            if (cell == null || cell == DBNull.Value) return 0m;
            if (decimal.TryParse(cell.ToString(), out decimal num)) return num;
            return 0m;
        }

        private bool ParseBool(object cell)
        {
            if (cell == null || cell == DBNull.Value) return false;
            var text = cell.ToString().Trim().ToLower();
            return text == "yes" || text == "true" || text == "1" || text == "sí" || text == "si";
        }

        private TimeSpan ParseTime(object cell)
        {
            if (cell == null || cell == DBNull.Value) return TimeSpan.Zero;
            if (cell is DateTime date) return date.TimeOfDay;
            if (DateTime.TryParse(cell.ToString(), out DateTime tempDate)) return tempDate.TimeOfDay;
            return TimeSpan.Zero;
        }
    }
}