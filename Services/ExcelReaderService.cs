using ExcelDataReader;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace ProyectoExcel.Services
{
    /// <summary>
    /// Lee el Excel maestro de solicitudes y lo descompone en 6 listas
    /// normalizadas (Empleados, Managers, CurrentRequestStatus, CodigosDePago,
    /// SubtiposValidos, Solicitudes) listas para ser persistidas por los DAO
    /// correspondientes. Encapsula la libreria ExcelDataReader y deduplica
    /// entidades por su clave natural durante la lectura.
    /// </summary>
    public class ExcelReaderService
    {
        /// <summary>
        /// Lee el archivo Excel y devuelve una tupla con las 6 listas
        /// normalizadas en el orden esperado por el flujo de import:
        /// (Empleados, Managers, Estados, CodigosDePago, Subtipos, Solicitudes).
        /// </summary>
        public (List<Empleado>, List<Manager>, List<CurrentRequestStatus>, List<CodigoDePago>, List<SubtipoValido>, List<Solicitud>) LeerArchivoExcelRelacional(string rutaArchivo)
        {
            var dicEmpleados = new Dictionary<int, Empleado>();
            var dicManagers = new Dictionary<int, Manager>();

            var dicStatus = new Dictionary<string, CurrentRequestStatus>();
            var dicCodigosPago = new Dictionary<string, CodigoDePago>();
            var dicSubtipos = new Dictionary<string, SubtipoValido>();

            var listaSolicitudes = new List<Solicitud>();

            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

            using (var stream = File.Open(rutaArchivo, FileMode.Open, FileAccess.Read))
            {
                using (var reader = ExcelReaderFactory.CreateReader(stream))
                {
                    var result = reader.AsDataSet();
                    var dataTable = result.Tables[0];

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

                    for (int i = headerRowIndex + 1; i < dataTable.Rows.Count; i++)
                    {
                        var row = dataTable.Rows[i];

                        if (row.IsNull(0) || string.IsNullOrWhiteSpace(row[0].ToString())) continue;

                        int.TryParse(row[0].ToString(), out int idEmpleado);
                        int.TryParse(row[5].ToString(), out int idManager);
                        int.TryParse(row[27].ToString(), out int idSolicitud);

                        if (idEmpleado == 0 || idSolicitud == 0) continue;

                        // 1. EMPLEADO 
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

                        // 2. MANAGER 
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

                        // 3. CURRENT REQUEST ESTATUS
                        var estatusStr = row[13]?.ToString();
                        CurrentRequestStatus estatusObj = null;
                        if (!string.IsNullOrWhiteSpace(estatusStr))
                        {
                            if (!dicStatus.TryGetValue(estatusStr, out estatusObj))
                            {
                                estatusObj = new CurrentRequestStatus { Nombre = estatusStr };
                                dicStatus.Add(estatusStr, estatusObj);
                            }
                        }

                        // 4. CODIGO DE PAGO
                        var codPagoStr = row[19]?.ToString();
                        CodigoDePago codPagoObj = null;
                        if (!string.IsNullOrWhiteSpace(codPagoStr))
                        {
                            if (!dicCodigosPago.TryGetValue(codPagoStr, out codPagoObj))
                            {
                                codPagoObj = new CodigoDePago { Codigo = codPagoStr };
                                dicCodigosPago.Add(codPagoStr, codPagoObj);
                            }
                        }

                        //5 SUBTIPO VALIDO 
                        var subtipoStr = row[9]?.ToString();
                        SubtipoValido subtipoObj = null;
                        if (!string.IsNullOrWhiteSpace(subtipoStr))
                        {
                            if (!dicSubtipos.TryGetValue(subtipoStr, out subtipoObj))
                            {
                                subtipoObj = new SubtipoValido { Codigo = subtipoStr };
                                dicSubtipos.Add(subtipoStr, subtipoObj);
                            }
                        }

                        // 6 SOLICITUD 
                        var solicitud = new Solicitud
                        {
                            IdSolicitud = idSolicitud,
                            IdEmpleado = idEmpleado,
                            ManagerID = idManager,

                            RequestType = row[8]?.ToString(),

                           
                            SubtipoObj = subtipoObj,

                            DateCreated = ParseDate(row[10]),
                            DateFirstSubmitted = ParseDate(row[11]),
                            DaysSinceFirstSubmission = ParseInt(row[12]),

                            CurrentRequestStatusObj = estatusObj,

                            CurrentRequestStatusDate = ParseDate(row[14]),
                            CurrentRequestStatusDesc = row[15]?.ToString(),
                            Validada = false,

                            Empleado = empleado,
                            Manager = manager
                        };

                        // 7. DETALLE DE SOLICITUD
                        solicitud.detalles = new DetalleSolicitud
                        {
                            IdSolicitud = idSolicitud,
                            FechaInicio = ParseDate(row[16]),
                            FechaFin = ParseDate(row[17]),
                            HoraInicio = ParseTime(row[18]),

                            CodigoDePagoObj = codPagoObj,

                            AmountInHours = ParseDecimal(row[20]),
                            SymbolicSourceType = row[21]?.ToString(),
                            SymbolicAmountType = row[22]?.ToString(),
                            UnavailableAmountHours = ParseDecimal(row[23]),
                            OverrideShift = ParseBool(row[24]),
                            CreateOpenShift = ParseBool(row[25]),
                            AutomaticApproval = ParseBool(row[26]),
                            CommentsNotes = row[28]?.ToString()
                        };

                        empleado.Solicitudes.Add(solicitud);
                        manager.Solicitudes.Add(solicitud);
                        listaSolicitudes.Add(solicitud);
                    }
                }
            }

            return (dicEmpleados.Values.ToList(), dicManagers.Values.ToList(), dicStatus.Values.ToList(), dicCodigosPago.Values.ToList(), dicSubtipos.Values.ToList(), listaSolicitudes);
        }

        // --- MÉTODOS AUXILIARES ---
        private DateTime? ParseDate(object cell)
        {
            if (cell == null || cell == DBNull.Value || string.IsNullOrWhiteSpace(cell.ToString())) return null;
            if (cell is DateTime date) return date;
            if (DateTime.TryParse(cell.ToString(), out DateTime parsedDate)) return parsedDate;
            return null;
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

        private TimeSpan? ParseTime(object cell)
{
    // Verificamos también que no sea un string vacío o con espacios
    if (cell == null || cell == DBNull.Value || string.IsNullOrWhiteSpace(cell.ToString())) 
        return null;
        
    if (cell is DateTime date) 
        return date.TimeOfDay;
        
    if (DateTime.TryParse(cell.ToString(), out DateTime tempDate)) 
        return tempDate.TimeOfDay;
        
    // Si no se pudo parsear pero había texto, devolvemos null en vez de TimeSpan.Zero
    return null; 
}
    }
}