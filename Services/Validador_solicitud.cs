using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services.RequestSubtype;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services;

/// <summary>
/// Motor de validacion generico que lee las reglas desde la tabla ReglasValidacion
/// en Azure SQL y las ejecuta dinamicamente sobre cada Solicitud.
/// Ya no contiene reglas hardcodeadas: todo se controla desde la BD.
/// </summary>
public class Validador_solicitud
{
    private readonly ReglaValidacionDAO _reglaDAO;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Validador_solicitud(ReglaValidacionDAO reglaDAO)
    {
        _reglaDAO = reglaDAO;
    }

    /// <summary>
    /// Valida una solicitud aplicando todas las reglas activas de la BD.
    /// </summary>
    public async Task<List<ValidationError>> ValidarAsync(Solicitud s)
    {
        var errores = new List<ValidationError>();

        // 1. Leer las reglas activas desde la BD
        var reglas = await _reglaDAO.ObtenerReglasActivasAsync();

        // 2. Iterar cada regla y evaluar
        foreach (var regla in reglas)
        {
            bool falla = EvaluarRegla(regla, s);

            if (falla)
            {
                errores.Add(new ValidationError
                {
                    Codigo = regla.Codigo,
                    Campo = regla.Campo,
                    Tabla = regla.Tabla,
                    Severidad = regla.Severidad,
                    Descripcion = regla.Descripcion
                });
            }
        }

        return errores;
    }

    /// <summary>
    /// Versión sincrona para compatibilidad con codigo existente.
    /// Internamente llama a la version asincrona.
    /// </summary>
    public List<ValidationError> Validar(Solicitud s)
    {
        return ValidarAsync(s).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Evalua una regla sobre una solicitud. Retorna true si la regla FALLA (hay error).
    /// </summary>
    private bool EvaluarRegla(ReglaValidacion regla, Solicitud s)
    {
        try
        {
            return regla.TipoValidacion switch
            {
                "OBLIGATORIO_ENTERO" => EvalObligatorioEntero(regla, s),
                "OBLIGATORIO_TEXTO" => EvalObligatorioTexto(regla, s),
                "OBLIGATORIO_FECHA" => EvalObligatorioFecha(regla, s),
                "FORMATO_EMAIL" => EvalFormatoEmail(regla, s),
                "FORMATO_ENTERO_POSITIVO" => EvalEnteroPositivo(regla, s),
                "FORMATO_RANGO_MAX" => EvalRangoMax(regla, s),
                "FORMATO_DECIMAL_NEGATIVO" => EvalDecimalNegativo(regla, s),
                "FORMATO_ESTADO_VALIDO" => EvalEstadoValido(regla, s),
                "FORMATO_SOLO_DIGITOS" => EvalSoloDigitos(regla, s),
                "FORMATO_LONGITUD_MAX" => EvalLongitudMax(regla, s),
                "FORMATO_FECHA_ANTERIOR_A_CAMPO" => EvalFechaAnteriorACampo(regla, s),
                "FORMATO_FECHA_FUTURA" => EvalFechaFutura(regla, s),
                "FORMATO_FECHA_FUTURA_DIAS" => EvalFechaFuturaDias(regla, s),
                "FORMATO_FECHA_MINIMA" => EvalFechaMinima(regla, s),
                "FORMATO_REGEX" => EvalRegex(regla, s),
                "FORMATO_CONTIENE_ESPACIO" => EvalContieneEspacio(regla, s),
                "FORMATO_MULTIPLO" => EvalMultiplo(regla, s),
                "SUBTIPO_VALIDO" => EvalSubtipoValido(regla, s),
                _ => false // Tipo desconocido: no falla
            };
        }
        catch
        {
            // Si hay error al evaluar (ej: campo nulo inesperado), no reportar fallo
            return false;
        }
    }

    // =========================================================================
    // METODOS DE EVALUACION POR TIPO
    // Cada uno retorna true si la regla FALLA (se debe agregar error)
    // =========================================================================

    private bool EvalObligatorioEntero(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is int intVal)
            return intVal == 0;
        return true; // Si no se puede obtener, falla
    }

    private bool EvalObligatorioTexto(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is string strVal)
            return string.IsNullOrWhiteSpace(strVal);
        return valor == null; // null = falla
    }

    private bool EvalObligatorioFecha(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is DateTime dt)
            return dt == default || dt == DateTime.MinValue;
        if (valor == null)
            return true; // null = fecha ausente
        return true; // Tipo no reconocido
    }

    private bool EvalFormatoEmail(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; // Si esta vacio, no aplica formato (ya lo valida OBLIGATORIO)
        return !EmailRegex.IsMatch(valor);
    }

    private bool EvalEnteroPositivo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is int intVal)
            return intVal <= 0;
        return false;
    }

    private bool EvalRangoMax(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal max))
            return false;

        if (valor is decimal decVal)
            return decVal > max;
        if (valor is int intVal)
            return intVal > max;
        return false;
    }

    private bool EvalDecimalNegativo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is decimal decVal)
            return decVal < 0;
        return false;
    }

    private bool EvalEstadoValido(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; // Si esta vacio, no aplica (ya lo valida OBLIGATORIO)

        if (string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;

        var valoresValidos = new HashSet<string>(
            regla.Parametro1.Split('|', StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);

        return !valoresValidos.Contains(valor.Trim());
    }

    private bool EvalSoloDigitos(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false;
        return valor.All(char.IsDigit);
    }

    private bool EvalLongitudMax(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false;
        if (!int.TryParse(regla.Parametro1, out int maxLen))
            return false;
        return valor.Length > maxLen;
    }

    private bool EvalFechaAnteriorACampo(ReglaValidacion regla, Solicitud s)
    {
        // CampoRuta = campo que se valida, Parametro1 = campo de referencia
        // Falla si CampoRuta < Parametro1 (ej: FechaFin < FechaInicio)
        var valorFecha = ObtenerFecha(regla.CampoRuta, s);
        var valorRef = ObtenerFecha(regla.Parametro1!, s);

        if (valorFecha == null || valorRef == null)
            return false;
        if (valorFecha.Value == DateTime.MinValue || valorRef.Value == DateTime.MinValue)
            return false;

        return valorFecha.Value < valorRef.Value;
    }

    private bool EvalFechaFutura(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;
        return fecha.Value > DateTime.Now;
    }

    private bool EvalFechaFuturaDias(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;
        if (!int.TryParse(regla.Parametro1, out int dias))
            return false;
        return fecha.Value > DateTime.Now.AddDays(dias);
    }

    private bool EvalFechaMinima(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;
        if (!DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime fechaMin))
            return false;
        return fecha.Value < fechaMin;
    }

    private bool EvalRegex(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor) || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;
        return !Regex.IsMatch(valor.Trim(), regla.Parametro1);
    }

    private bool EvalContieneEspacio(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false;
        return !valor.Trim().Contains(' ');
    }

    private bool EvalMultiplo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is not decimal decVal || decVal <= 0)
            return false;
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal multiplo))
            return false;
        return (decVal % multiplo) != 0;
    }

    private bool EvalSubtipoValido(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; // Si esta vacio, no aplica (ya lo valida OBLIGATORIO)
        return !Lista_subtype.EsSubtypeValido(valor);
    }

    // =========================================================================
    // HELPER: Obtener valor de un campo usando la ruta (ej: "Empleado.NombreEmpleado")
    // =========================================================================

    /// <summary>
    /// Obtiene el valor de un campo de la Solicitud usando una ruta de navegacion.
    /// Soporta rutas como: "IdEmpleado", "Empleado.NombreEmpleado", "detalles.AmountInHours", etc.
    /// </summary>
    private object? ObtenerValor(string campoRuta, Solicitud s)
    {
        if (string.IsNullOrWhiteSpace(campoRuta))
            return null;

        return campoRuta switch
        {
            // Campos directos de Solicitud
            "IdSolicitud" => s.IdSolicitud,
            "IdEmpleado" => s.IdEmpleado,
            "ManagerID" => s.ManagerID,
            "RequestType" => s.RequestType,
            "RequestSubtype" => s.RequestSubtype,
            "DateCreated" => s.DateCreated,
            "DateFirstSubmitted" => s.DateFirstSubmitted,
            "DaysSinceFirstSubmission" => s.DaysSinceFirstSubmission,
            "CurrentRequestStatus" => s.CurrentRequestStatus,
            "CurrentRequestStatusDate" => s.CurrentRequestStatusDate,
            "CurrentRequestStatusDesc" => s.CurrentRequestStatusDesc,
            "Validada" => s.Validada,

            // Campos de Empleado
            "Empleado.NombreEmpleado" => s.Empleado?.NombreEmpleado,
            "Empleado.EmployeeEmail" => s.Empleado?.EmployeeEmail,
            "Empleado.CurrentEmployeePayrule" => s.Empleado?.CurrentEmployeePayrule,
            "Empleado.CurrentEmployeeAccrualProfile" => s.Empleado?.CurrentEmployeeAccrualProfile,

            // Campos de Manager
            "Manager.ManagerName" => s.Manager?.ManagerName,
            "Manager.ManagerEmail" => s.Manager?.ManagerEmail,

            // Campos de DetalleSolicitud
            "detalles.FechaInicio" => s.detalles?.FechaInicio,
            "detalles.FechaFin" => s.detalles?.FechaFin,
            "detalles.HoraInicio" => s.detalles?.HoraInicio,
            "detalles.CodigoDePago" => s.detalles?.CodigoDePago,
            "detalles.AmountInHours" => s.detalles?.AmountInHours,
            "detalles.SymbolicSourceType" => s.detalles?.SymbolicSourceType,
            "detalles.SymbolicAmountType" => s.detalles?.SymbolicAmountType,
            "detalles.UnavailableAmountHours" => s.detalles?.UnavailableAmountHours,
            "detalles.OverrideShift" => s.detalles?.OverrideShift,
            "detalles.CreateOpenShift" => s.detalles?.CreateOpenShift,
            "detalles.AutomaticApproval" => s.detalles?.AutomaticApproval,
            "detalles.CommentsNotes" => s.detalles?.CommentsNotes,

            _ => null
        };
    }

    /// <summary>
    /// Helper para obtener un valor como DateTime? de una ruta de campo.
    /// </summary>
    private DateTime? ObtenerFecha(string campoRuta, Solicitud s)
    {
        var valor = ObtenerValor(campoRuta, s);
        if (valor is DateTime dt)
            return dt;
        return null;
    }
}
