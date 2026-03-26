using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services.RequestSubtype;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services
{
    private readonly EmpresaValidaDAO _empresaDAO;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> StatusValidos = new(StringComparer.OrdinalIgnoreCase)

    {
        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);


    public Validador_solicitud(EmpresaValidaDAO empresaDAO)
    {
        _empresaDAO = empresaDAO;
    }

    public async Task<List<ValidationError>> ValidarAsync(Solicitud s)
    {
        var errores = new List<ValidationError>();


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

        // OBL-014: FechaInicio - NULL o no asignada
        if (s.detalles != null &&
            (!s.detalles.FechaInicio.HasValue || s.detalles.FechaInicio == DateTime.MinValue))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-014", Campo = "FechaInicio", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "Fecha de inicio es obligatoria"
            });

        // OBL-015: FechaFin - NULL o no asignada
        if (s.detalles != null &&
            (!s.detalles.FechaFin.HasValue || s.detalles.FechaFin == DateTime.MinValue))
            errores.Add(new ValidationError
            {
                Codigo = "OBL-015", Campo = "FechaFin", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "Fecha de fin es obligatoria"
            });

        // OBL-016: AmountInHours - Valor 0 (sin horas registradas)
        //if (s.detalles != null && s.detalles.AmountInHours == 0)
        //    errores.Add(new ValidationError
        //    {
        //        Codigo = "OBL-016", Campo = "AmountInHours", Tabla = "DetalleSolicitud",
        //        Severidad = "WARNING", Descripcion = "Amount in Hours es obligatorio (no puede ser 0)"
        //    });

        // OBL-017: IdSolicitud - NULL (valor 0 indica que no se asignó)
        if (s.IdSolicitud == 0)
            errores.Add(new ValidationError
            {
                Codigo = "OBL-017", Campo = "IdSolicitud", Tabla = "Solicitudes",
                Severidad = "ERROR", Descripcion = "Id. de solicitud es obligatorio"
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
                Descripcion = "Valores válidos: submitted, approved, retract."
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
                .FirstOrDefault(p => p.StartsWith("ES1-", StringComparison.OrdinalIgnoreCase)
                                  || p.StartsWith("PT1", StringComparison.OrdinalIgnoreCase));

            // CMT-002: No contiene código válido (ES1-... o PT1...)
            if (codigoEncontrado == null)
            {
                errores.Add(new ValidationError
                {
                    Codigo = "CMT-002", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                    Severidad = "ERROR",
                    Descripcion = "Comments/Notes debe contener un código válido que empiece por ES1- o PT1"
                });
            }
            else
            {
                // Detectar empresa de la base de datos (dbo.EmpresasValidas)
                var empresaEncontrada = await _empresaDAO.ObtenerEmpresaEncontradaAsync(s.detalles.CommentsNotes);

                // CMT-003: No se detecta empresa de la lista maestra
                if (empresaEncontrada == null)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-003", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "WARNING",
                        Descripcion = "Comments/Notes no contiene una empresa reconocida de la lista."
                    });
                }

                // Contar palabras descriptivas: excluir código y nombre de empresa
                var textoLimpio = s.detalles.CommentsNotes;
                textoLimpio = textoLimpio.Replace(codigoEncontrado, "", StringComparison.OrdinalIgnoreCase);

                if (empresaEncontrada != null)
                {
                    var idx = textoLimpio.IndexOf(empresaEncontrada, StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                        textoLimpio = textoLimpio.Remove(idx, empresaEncontrada.Length);
                }

                var palabrasComentario = textoLimpio
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p.Any(char.IsLetterOrDigit))
                    .ToArray();

                // CMT-004: Sin comentario descriptivo (solo código + empresa)
                if (palabrasComentario.Length == 0)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-004", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "WARNING",
                        Descripcion = "Comments/Notes no contiene comentario descriptivo además del código y empresa"
                    });
                }
            }
        }
        // FMT-011: NombreEmpleado - Longitud excesiva
        if (!string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado) &&
            s.Empleado.NombreEmpleado.Length > 70)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-011", Campo = "NombreEmpleado", Tabla = "Empleados",
                Severidad = "WARNING", Descripcion = "Nombre del empleado excede 70 caracteres"
            });

        // FMT-012: ManagerName - Longitud excesiva
        if (!string.IsNullOrWhiteSpace(s.Manager?.ManagerName) &&
            s.Manager.ManagerName.Length > 150)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-012", Campo = "ManagerName", Tabla = "Managers",
                Severidad = "WARNING", Descripcion = "Nombre del manager excede 150 caracteres"
            });

        // FMT-013: FechaInicio - Demasiado lejana en el futuro (más de 365 días)
        if (s.detalles?.FechaInicio.HasValue == true &&
            s.detalles.FechaInicio.Value > DateTime.Now.AddDays(365))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-013", Campo = "FechaInicio", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Fecha de inicio supera un año en el futuro, posible error de captura"
            });

        // FMT-014: FechaInicio - Demasiado antigua (anterior al año 2010)
        if (s.detalles?.FechaInicio.HasValue == true &&
            s.detalles.FechaInicio.Value != DateTime.MinValue &&
            s.detalles.FechaInicio.Value < new DateTime(2010, 1, 1))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-014", Campo = "FechaInicio", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Fecha de inicio anterior a 2010, posible error de parseo"
            });

        // FMT-015: DateFirstSubmitted - No debería ser futura
        if (s.DateFirstSubmitted.HasValue &&
            s.DateFirstSubmitted.Value != DateTime.MinValue &&
            s.DateFirstSubmitted.Value > DateTime.Now)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-015", Campo = "DateFirstSubmitted", Tabla = "Solicitudes",
                Severidad = "WARNING", Descripcion = "Date First Submitted no debería ser una fecha futura"
            });

        // FMT-016: CurrentRequestStatusDate no debería ser anterior a DateFirstSubmitted
        if (s.DateFirstSubmitted.HasValue && s.CurrentRequestStatusDate.HasValue &&
            s.DateFirstSubmitted.Value != DateTime.MinValue &&
            s.CurrentRequestStatusDate.Value != DateTime.MinValue &&
            s.CurrentRequestStatusDate.Value < s.DateFirstSubmitted.Value)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-016", Campo = "CurrentRequestStatusDate", Tabla = "Solicitudes",
                Severidad = "WARNING",
                Descripcion = "Fecha del estado actual no puede ser anterior a Date First Submitted"
            });

        // FMT-017: CodigoDePago - Solo caracteres alfanuméricos y guiones
        if (!string.IsNullOrWhiteSpace(s.detalles?.CodigoDePago) &&
            !Regex.IsMatch(s.detalles.CodigoDePago.Trim(), @"^[a-zA-Z0-9\s\-_]+$"))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-017", Campo = "CodigoDePago", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Código de pago contiene caracteres especiales no esperados"
            });

        // FMT-018: NombreEmpleado - Debería contener al menos nombre y apellido (un espacio)
        if (!string.IsNullOrWhiteSpace(s.Empleado?.NombreEmpleado) &&
            !s.Empleado.NombreEmpleado.Trim().Contains(' '))
            errores.Add(new ValidationError
            {
                Codigo = "FMT-018", Campo = "NombreEmpleado", Tabla = "Empleados",
                Severidad = "WARNING", Descripcion = "Se esperan al menos nombre y apellido"
            });

        // FMT-019: IdEmpleado - Fuera de rango razonable (1 a 9,999,999)
        if (s.IdEmpleado > 9999999)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-019", Campo = "IdEmpleado", Tabla = "Solicitudes",
                Severidad = "WARNING", Descripcion = "Id. del empleado fuera del rango esperado (máx 9,999,999)"
            });

        // FMT-020: AmountInHours - No es múltiplo de 0.5
        if (s.detalles != null && s.detalles.AmountInHours > 0 &&
            (s.detalles.AmountInHours % 0.5m) != 0)
            errores.Add(new ValidationError
            {
                Codigo = "FMT-020", Campo = "AmountInHours", Tabla = "DetalleSolicitud",
                Severidad = "WARNING", Descripcion = "Las horas normalmente son múltiplos de 0.5"
            });

        return errores;

    }
}