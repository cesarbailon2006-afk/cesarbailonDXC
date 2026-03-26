using ProyectoExcel.Models;
using ProyectoExcel.Services.RequestSubtype;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services
{
    public class Validador_solicitud
    {
        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // OJO: Si ahora tu estado viene de base de datos, quizás esta validación manual 
        // ya no sea tan necesaria, pero te la dejo adaptada por si quieres validar nombres de estado.
        private static readonly HashSet<string> StatusValidos = new(StringComparer.OrdinalIgnoreCase)
        {
            "submitted", "approved", "retract", "pending", "rejected", "cancelled"
        };

        public List<ValidationError> Validar(Solicitud s)
        {
            var errores = new List<ValidationError>();

           /*
            // --- Reglas de campos obligatorios ---

            // OBL-001: IdEmpleado
            if (s.IdEmpleado == 0)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-001",
                    Campo = "IdEmpleado",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Id. del empleado es obligatorio"
                });

            // OBL-002: NombreEmpleado
            if (string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-002",
                    Campo = "NombreEmpleado",
                    Tabla = "Empleados",
                    Severidad = "ERROR",
                    Descripcion = "Nombre empleado es obligatorio"
                });

            // OBL-003: EmployeeEmail
            if (string.IsNullOrWhiteSpace(s.Empleado?.EmployeeEmail))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-003",
                    Campo = "EmployeeEmail",
                    Tabla = "Empleados",
                    Severidad = "ERROR",
                    Descripcion = "Employee E-mail es obligatorio"
                });

            // OBL-004: CurrentEmployeePayrule
            if (string.IsNullOrWhiteSpace(s.Empleado?.CurrentEmployeePayrule))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-004",
                    Campo = "CurrentEmployeePayrule",
                    Tabla = "Empleados",
                    Severidad = "ERROR",
                    Descripcion = "Current Employee Payrule es obligatorio"
                });

            // OBL-005: ManagerID
            if (s.ManagerID == 0)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-005",
                    Campo = "ManagerID",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Current Manager ID es obligatorio"
                });

            // OBL-006: ManagerName
            if (string.IsNullOrWhiteSpace(s.Manager?.ManagerName))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-006",
                    Campo = "ManagerName",
                    Tabla = "Managers",
                    Severidad = "ERROR",
                    Descripcion = "Current Manager Name es obligatorio"
                });

            // OBL-007: ManagerEmail
            if (string.IsNullOrWhiteSpace(s.Manager?.ManagerEmail))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-007",
                    Campo = "ManagerEmail",
                    Tabla = "Managers",
                    Severidad = "ERROR",
                    Descripcion = "Current Manager E-mail es obligatorio"
                });

            // OBL-008: RequestSubtype
            if (string.IsNullOrWhiteSpace(s.RequestSubtype))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-008",
                    Campo = "RequestSubtype",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Request Subtype es obligatorio"
                });

            // OBL-009: DateFirstSubmitted
            if (s.DateFirstSubmitted == default || s.DateFirstSubmitted == DateTime.MinValue)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-009",
                    Campo = "DateFirstSubmitted",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Date First Submitted es obligatorio"
                });

            // OBL-010: CurrentRequestStatus - Ahora validamos que el ID no sea nulo ni menor o igual a 0
            if (!s.IdCurrentRequestStatus.HasValue || s.IdCurrentRequestStatus <= 0)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-010",
                    Campo = "IdCurrentRequestStatus",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Current Request Status es obligatorio"
                });

            // OBL-011: CurrentRequestStatusDate
            if (s.CurrentRequestStatusDate == default || s.CurrentRequestStatusDate == DateTime.MinValue)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-011",
                    Campo = "CurrentRequestStatusDate",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Current Request Status Date es obligatorio"
                });

            // OBL-012: CodigoDePago - Ahora validamos que el ID no sea nulo ni menor o igual a 0
            if (s.detalles == null || !s.detalles.IdCodigoDePago.HasValue || s.detalles.IdCodigoDePago <= 0)
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-012",
                    Campo = "IdCodigoDePago",
                    Tabla = "DetalleSolicitud",
                    Severidad = "ERROR",
                    Descripcion = "Código de pago es obligatorio"
                });

            // OBL-013: RequestSubtype - Válido en catálogo
            if (!string.IsNullOrWhiteSpace(s.RequestSubtype) &&
                !Lista_subtype.EsSubtypeValido(s.RequestSubtype))
                errores.Add(new ValidationError
                {
                    Codigo = "OBL-013",
                    Campo = "RequestSubtype",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Request Subtype no coincide con ningún subtipo válido del catálogo GTOR"
                });

            // --- Reglas de formato ---

            // FMT-001: EmployeeEmail
            if (!string.IsNullOrWhiteSpace(s.Empleado?.EmployeeEmail) &&
                !EmailRegex.IsMatch(s.Empleado.EmployeeEmail))
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-001",
                    Campo = "EmployeeEmail",
                    Tabla = "Empleados",
                    Severidad = "ERROR",
                    Descripcion = "Debe cumplir formato usuario@dominio.ext"
                });

            // FMT-002: ManagerEmail
            if (!string.IsNullOrWhiteSpace(s.Manager?.ManagerEmail) &&
                !EmailRegex.IsMatch(s.Manager.ManagerEmail))
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-002",
                    Campo = "ManagerEmail",
                    Tabla = "Managers",
                    Severidad = "ERROR",
                    Descripcion = "Debe cumplir formato usuario@dominio.ext"
                });

            // FMT-003: IdEmpleado
            if (s.IdEmpleado <= 0)
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-003",
                    Campo = "IdEmpleado",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Debe ser entero positivo"
                });

            // FMT-004: ManagerID
            if (s.ManagerID <= 0)
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-004",
                    Campo = "ManagerID",
                    Tabla = "Solicitudes",
                    Severidad = "ERROR",
                    Descripcion = "Debe ser entero positivo"
                });

            // FMT-005: AmountInHours (Negativo)
            if (s.detalles != null && s.detalles.AmountInHours < 0)
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-005",
                    Campo = "AmountInHours",
                    Tabla = "DetalleSolicitud",
                    Severidad = "ERROR",
                    Descripcion = "No se aceptan valores negativos"
                });

            // FMT-006: AmountInHours (Excesivo)
            if (s.detalles != null && s.detalles.AmountInHours > 24)
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-006",
                    Campo = "AmountInHours",
                    Tabla = "DetalleSolicitud",
                    Severidad = "WARNING",
                    Descripcion = "Superar 24h es inusual"
                });

            // FMT-007: CurrentRequestStatus - Validación del nombre (Opcional, si tienes el objeto cargado)
            if (s.CurrentRequestStatusObj != null &&
                !string.IsNullOrWhiteSpace(s.CurrentRequestStatusObj.Nombre) &&
                !StatusValidos.Contains(s.CurrentRequestStatusObj.Nombre.Trim()))
            {
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-007",
                    Campo = "CurrentRequestStatus",
                    Tabla = "Solicitudes",
                    Severidad = "WARNING",
                    Descripcion = "El nombre del estado no es uno de los estándar (submitted, approved, retract, pending, rejected, cancelled)"
                });
            }

            // FMT-008: NombreEmpleado (Solo dígitos)
            if (!string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado) &&
                s.Empleado.NombreEmpleado.All(char.IsDigit))
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-008",
                    Campo = "NombreEmpleado",
                    Tabla = "Empleados",
                    Severidad = "WARNING",
                    Descripcion = "Nombre no debe ser solo números"
                });

            // FMT-009: ManagerName (Solo dígitos)
            if (!string.IsNullOrWhiteSpace(s.Manager?.ManagerName) &&
                s.Manager.ManagerName.All(char.IsDigit))
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-009",
                    Campo = "ManagerName",
                    Tabla = "Managers",
                    Severidad = "WARNING",
                    Descripcion = "Nombre no debe ser solo números"
                });

            // FMT-010: FechaFin anterior a FechaInicio
            if (s.detalles != null &&
                s.detalles.FechaInicio.HasValue &&
                s.detalles.FechaFin.HasValue &&
                s.detalles.FechaFin.Value < s.detalles.FechaInicio.Value)
                errores.Add(new ValidationError
                {
                    Codigo = "FMT-010",
                    Campo = "FechaFin",
                    Tabla = "DetalleSolicitud",
                    Severidad = "WARNING",
                    Descripcion = "Fecha fin no puede ser anterior a fecha inicio"
                });
           */
            return errores;
        }
    }
}