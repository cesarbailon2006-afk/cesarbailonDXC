using ProyectoExcel.Models;
using ProyectoExcel.Services.RequestSubtype;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services;

public class Validador_solicitud
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> StatusValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "submitted", "approved", "retract", "pending", "rejected", "cancelled"
    };

    public List<ValidationError> Validar(Solicitud s)
    {
        var errores = new List<ValidationError>();

        // Reglas de campos obligatorios

        // OBL-001: IdEmpleado - NULL (valor 0 indica que no se asignó)
        if (s.IdEmpleado == 0)
            errores.Add(new ValidationError
            {
                Codigo = "OBL-001", Campo = "IdEmpleado", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Id. del empleado es obligatorio"
            });

        // OBL-002: NombreEmpleado - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-002", Campo = "NombreEmpleado", Tabla = "Empleados",
                Severidad = "ERROR", Descripcion = "Nombre empleado es obligatorio"
            });

        // OBL-003: EmployeeEmail - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.Empleado?.EmployeeEmail))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-003", Campo = "EmployeeEmail", Tabla = "Empleados",
                Severidad = "ERROR", Descripcion = "Employee E-mail es obligatorio"
            });

        // OBL-004: CurrentEmployeePayrule - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.Empleado?.CurrentEmployeePayrule))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-004", Campo = "CurrentEmployeePayrule", Tabla = "Empleados",
                Severidad = "ERROR", Descripcion = "Current Employee Payrule es obligatorio"
            });

        // OBL-005: ManagerID - NULL (valor 0 indica que no se asignó)
        if (s.ManagerID == 0)
            errores.Add(new ValidationError
            {
                Codigo = "OBL-005", Campo = "ManagerID", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Current Manager ID es obligatorio"
            });

        // OBL-006: ManagerName - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.Manager?.ManagerName))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-006", Campo = "ManagerName", Tabla = "Managers",
                Severidad = "ERROR", Descripcion = "Current Manager Name es obligatorio"
            });

        // OBL-007: ManagerEmail - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.Manager?.ManagerEmail))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-007", Campo = "ManagerEmail", Tabla = "Managers",
                Severidad = "ERROR", Descripcion = "Current Manager E-mail es obligatorio"
            });

        // OBL-008: RequestSubtype - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.RequestSubtype))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-008", Campo = "RequestSubtype", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Request Subtype es obligatorio"
            });

        // OBL-009: DateFirstSubmitted - NULL (DateTime.MinValue indica no asignado)
        if (s.DateFirstSubmitted == default || s.DateFirstSubmitted == DateTime.MinValue)
            errores.Add(new ValidationError
            {
                Codigo = "OBL-009", Campo = "DateFirstSubmitted", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Date First Submitted es obligatorio"
            });

        // OBL-010: CurrentRequestStatus - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.CurrentRequestStatus))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-010", Campo = "CurrentRequestStatus", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Current Request Status es obligatorio"
            });

        // OBL-011: CurrentRequestStatusDate - NULL (DateTime.MinValue indica no asignado)
        if (s.CurrentRequestStatusDate == default || s.CurrentRequestStatusDate == DateTime.MinValue)
            errores.Add(new ValidationError
            {
                Codigo = "OBL-011", Campo = "CurrentRequestStatusDate", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Current Request Status Date es obligatorio"
            });

        // OBL-012: CodigoDePago - Obligatorio 
        if (/*s.detalles != null && s.detalles.AmountInHours > 0 &&*/
            string.IsNullOrWhiteSpace(s.detalles.CodigoDePago))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-012", Campo = "CodigoDePago", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "Código de pago es obligatorio "
            });

        // OBL-013: RequestSubtype - No coincide con ningún subtipo válido
        if (!string.IsNullOrWhiteSpace(s.RequestSubtype) &&
            !Lista_subtype.EsSubtypeValido(s.RequestSubtype))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-013", Campo = "RequestSubtype", Tabla = "Solicitudes",
                Severidad = "ERROR",
                Descripcion = "Request Subtype no coincide con ningún subtipo válido del catálogo GTOR"
            });

        // Reglas de formato

        // FMT-001: EmployeeEmail - Patrón email inválido
        if (!string.IsNullOrWhiteSpace(s.Empleado?.EmployeeEmail) &&
            !EmailRegex.IsMatch(s.Empleado.EmployeeEmail))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-001", Campo = "EmployeeEmail", Tabla = "Empleados",
                Severidad = "ERROR", Descripcion = "Debe cumplir formato usuario@dominio.ext"
            });

        // FMT-002: ManagerEmail - Patrón email inválido
        if (!string.IsNullOrWhiteSpace(s.Manager?.ManagerEmail) &&
            !EmailRegex.IsMatch(s.Manager.ManagerEmail))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-002", Campo = "ManagerEmail", Tabla = "Managers",
                Severidad = "ERROR", Descripcion = "Debe cumplir formato usuario@dominio.ext"
            });

        // FMT-003: IdEmpleado - Valor <= 0
        if (s.IdEmpleado <= 0)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-003", Campo = "IdEmpleado", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Debe ser entero positivo"
            });

        // FMT-004: ManagerID - Valor <= 0
        if (s.ManagerID <= 0)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-004", Campo = "ManagerID", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Debe ser entero positivo"
            });

        // FMT-005: AmountInHours - Valor negativo
        if (s.detalles != null && s.detalles.AmountInHours < 0)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-005", Campo = "AmountInHours", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "No se aceptan valores negativos"
            });

        // FMT-006: AmountInHours - Valor > 24
        if (s.detalles != null && s.detalles.AmountInHours > 24)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-006", Campo = "AmountInHours", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Superar 24h es inusual"
            });

        // FMT-007: CurrentRequestStatus - Valor no reconocido
        if (!string.IsNullOrWhiteSpace(s.CurrentRequestStatus) &&
            !StatusValidos.Contains(s.CurrentRequestStatus.Trim()))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-007", Campo = "CurrentRequestStatus", Tabla = "Solicitudes",
                Severidad = "WARNING",
                Descripcion = "Valores válidos: submitted, approved, retract, pending, rejected, cancelled"
            });

        // FMT-008: NombreEmpleado - Solo dígitos
        if (!string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado) &&
            s.Empleado.NombreEmpleado.All(char.IsDigit))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-008", Campo = "NombreEmpleado", Tabla = "Empleados",
                Severidad = "WARNING", Descripcion = "Nombre no debe ser solo números"
            });

        // FMT-009: ManagerName - Solo dígitos
        if (!string.IsNullOrWhiteSpace(s.Manager?.ManagerName) &&
            s.Manager.ManagerName.All(char.IsDigit))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-009", Campo = "ManagerName", Tabla = "Managers",
                Severidad = "WARNING", Descripcion = "Nombre no debe ser solo números"
            });

        // FMT-010: FechaFin anterior a FechaInicio
        if (s.detalles != null &&
            s.detalles.FechaInicio != DateTime.MinValue &&
            s.detalles.FechaFin != DateTime.MinValue &&
            s.detalles.FechaFin < s.detalles.FechaInicio)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-010", Campo = "FechaFin", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Fecha fin no puede ser anterior a fecha inicio"
            });

        // Reglas de Comments/Notes

        // CMT-001: CommentsNotes - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.detalles?.CommentsNotes))
        {
            errores.Add(new ValidationError
            {
                Codigo = "CMT-001", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "Comments/Notes es obligatorio"
            });
        }
        else
        {
            var palabras = s.detalles.CommentsNotes
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            var codigoEncontrado = palabras
                .FirstOrDefault(p => p.StartsWith("ES1-1", StringComparison.OrdinalIgnoreCase)
                                  || p.StartsWith("PT1", StringComparison.OrdinalIgnoreCase));

            // CMT-002: No contiene código válido (ES1-1... o PT1...)
            if (codigoEncontrado == null)
            {
                errores.Add(new ValidationError
                {
                    Codigo = "CMT-002", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                    Severidad = "ERROR",
                    Descripcion = "Comments/Notes debe contener un código válido que empiece por ES1-1 o PT1"
                });
            }
            else
            {
                var palabrasRestantes = palabras
                    .Where(p => p != codigoEncontrado)
                    .ToArray();

                // CMT-003: Código válido pero sin contenido restante
                if (palabrasRestantes.Length == 0)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-003", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "ERROR",
                        Descripcion = "Comments/Notes solo contiene el código, falta contenido descriptivo"
                    });
                }
                // CMT-004: Código válido pero contenido restante escaso (1-2 palabras)
                else if (palabrasRestantes.Length <= 2)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-004", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "WARNING",
                        Descripcion = $"Comments/Notes tiene contenido escaso ({palabrasRestantes.Length} palabra(s) además del código)"
                    });
                }
                // 3+ palabras restantes → validación correcta, no se añade error
            }
        }

        return errores;
    }
}
