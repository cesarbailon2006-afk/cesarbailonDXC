using ProyectoExcel.Models;

using ProyectoExcel.Models.DAO;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services;

/// <summary>
/// Motor de validacion que combina dos niveles de reglas:
/// 1. Reglas genericas (ReglasValidacion): campos obligatorios, formato, fechas.
/// 2. Reglas por categoria (ReglasCategoria): segun el tipo de subtipo (ON_CALL, INTERVENCION, etc.).
/// Los subtipos y su clasificacion se leen desde SubtiposValidos.
/// Si un subtipo no esta clasificado en BD, se usa parsing por keywords como fallback.
/// </summary>
public class Validador_solicitud
{
    private readonly ReglaValidacionDAO _reglaDAO;
    private readonly SubtipoValidoDAO _subtipoDAO;
    private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
    private readonly EmpresaValidaDAO _empresaDAO;
    private readonly ReglaComentarioDAO _reglaComentarioDAO;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex HoraRegex = new(
        @"^(\d{1,2}):(\d{2})\s*(AM|PM)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Validador_solicitud(
        ReglaValidacionDAO reglaDAO,
        SubtipoValidoDAO subtipoDAO,
        ReglaCategoriaDAO reglaCategoriaDAO,
        EmpresaValidaDAO empresaDAO,
        ReglaComentarioDAO reglaComentarioDAO)
    {
        _reglaDAO = reglaDAO;
        _subtipoDAO = subtipoDAO;
        _reglaCategoriaDAO = reglaCategoriaDAO;
        _empresaDAO = empresaDAO;
        _reglaComentarioDAO = reglaComentarioDAO;
    }

    /// <summary>
    /// Valida una solicitud aplicando:
    /// 1. Reglas genericas (ReglasValidacion)
    /// 2. Reglas contextuales por categoria del subtipo (ReglasCategoria)
    /// 3. Reglas de CommentsNotes (ReglasComentario)
    /// </summary>
    public async Task<List<ValidationError>> ValidarAsync(Solicitud s)
    {
        var errores = new List<ValidationError>();

        // 1. Reglas genericas
        var reglas = await _reglaDAO.ObtenerReglasActivasAsync();
        var subtiposValidos = await _subtipoDAO.ObtenerSubtiposActivosAsync();

        foreach (var regla in reglas)
        {
            bool falla = EvaluarRegla(regla, s, subtiposValidos);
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

        // 2. Reglas contextuales por categoria del subtipo
        // Null-safe: si la solicitud viene del model binder (POST de Edit) puede no traer SubtipoObj.
        var codigoSubtipo = s.SubtipoObj?.Codigo;

        if (!string.IsNullOrWhiteSpace(codigoSubtipo))
        {
            var subtipo = await _subtipoDAO.ObtenerSubtipoAsync(codigoSubtipo);
            var categoria = subtipo?.Categoria ?? ParsearCategoriaFallback(codigoSubtipo);
            var turno = subtipo?.Turno ?? ParsearTurnoFallback(codigoSubtipo);

            if (!string.IsNullOrEmpty(categoria))
            {
                var reglasCategoria = await _reglaCategoriaDAO.ObtenerReglasPorCategoriaAsync(categoria);

                foreach (var regla in reglasCategoria)
                {
                    // Filtrar por turno si la regla aplica a uno especifico
                    if (!string.IsNullOrEmpty(regla.AplicaATurno) && regla.AplicaATurno != turno)
                        continue;

                    bool falla = EvaluarReglaCategoria(regla, s, subtipo);
                    if (falla)
                    {
                        errores.Add(new ValidationError
                        {
                            Codigo = regla.Codigo,
                            Campo = regla.TipoValidacion,
                            Tabla = "Categoria",
                            Severidad = regla.Severidad,
                            Descripcion = regla.Descripcion
                        });
                    }
                }
            }
        }

        // 3. Reglas de CommentsNotes.
        // Se envuelve en try/catch para que, si la tabla ReglasComentario aun no
        // existe en la BD destino, el resto de la validacion siga funcionando.
        try
        {
            errores.AddRange(await ValidarAsync_Comment(s));
        }
        catch
        {
            // Silenciar para no romper la pagina; la causa habitual es que el
            // script CreateReglasComentario.sql no se ha ejecutado en la BD.
        }

        return errores;
    }

    /// <summary>
    /// Version sincrona para compatibilidad con codigo existente.
    /// ValidarAsync ya incluye las reglas de comentarios.
    /// </summary>
    public List<ValidationError> Validar(Solicitud s)
    {
        return ValidarAsync(s).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Evalua una regla sobre una solicitud. Retorna true si la regla FALLA (hay error).
    /// </summary>
    private bool EvaluarRegla(ReglaValidacion regla, Solicitud s, HashSet<string> subtiposValidos)
    {
        try
        {
            return regla.TipoValidacion switch
            {
                "OBLIGATORIO_ENTERO" => EvalObligatorioEntero(regla, s),//
                "OBLIGATORIO_TEXTO" => EvalObligatorioTexto(regla, s),//
                "OBLIGATORIO_FECHA" => EvalObligatorioFecha(regla, s),
                "FORMATO_EMAIL" => EvalFormatoEmail(regla, s),//
                "FORMATO_ENTERO_POSITIVO" => EvalEnteroPositivo(regla, s),
                "FORMATO_RANGO_MAX" => EvalRangoMax(regla, s),
                "FORMATO_DECIMAL_NEGATIVO" => EvalDecimalNegativo(regla, s),
                "FORMATO_ESTADO_VALIDO" => EvalEstadoValido(regla, s),
                "FORMATO_SOLO_DIGITOS" => EvalSoloDigitos(regla, s),//
                "FORMATO_LONGITUD_MAX" => EvalLongitudMax(regla, s), //
                "FORMATO_FECHA_ANTERIOR_A_CAMPO" => EvalFechaAnteriorACampo(regla, s),
                "FORMATO_FECHA_FUTURA" => EvalFechaFutura(regla, s),
                "FORMATO_FECHA_FUTURA_DIAS" => EvalFechaFuturaDias(regla, s),
                "FORMATO_FECHA_MINIMA" => EvalFechaMinima(regla, s),



                "FORMATO_REGEX" => EvalRegex(regla, s),
                "FORMATO_CONTIENE_ESPACIO" => EvalContieneEspacio(regla, s),

                // Revisar Evaluacion
                "FORMATO_MULTIPLO" => EvalMultiplo(regla, s),

                // Subtipos validos, no se necesita modificar, en caso de necesitar nuevos subtipos, estos se pueden añadir directamente a su tabla
                "SUBTIPO_VALIDO" => EvalSubtipoValido(regla, s, subtiposValidos),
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

    private bool EvalSubtipoValido(ReglaValidacion regla, Solicitud s, HashSet<string> subtiposValidos)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; // Si esta vacio, no aplica (ya lo valida OBLIGATORIO)
        return !subtiposValidos.Contains(valor.Trim());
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
            "RequestSubtype" => s.SubtipoObj.Codigo ,
            "DateCreated" => s.DateCreated,
            "DateFirstSubmitted" => s.DateFirstSubmitted,
            "DaysSinceFirstSubmission" => s.DaysSinceFirstSubmission,
            "CurrentRequestStatus" => s.IdCurrentRequestStatus,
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
            "detalles.CodigoDePago" => s.detalles?.IdCodigoDePago,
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

    // =========================================================================
    // EVALUACION DE REGLAS POR CATEGORIA
    // Cada metodo retorna true si la regla FALLA (se debe agregar error)
    // =========================================================================

    /// <summary>
    /// Evalua una regla de categoria sobre una solicitud.
    /// Retorna true si la regla FALLA (hay error).
    /// El parametro 'subtipo' es la clasificacion canonica desde BD
    /// (EsFestivo / EsFinDeSemana) usada cuando aplica.
    /// </summary>
    private bool EvaluarReglaCategoria(ReglaCategoria regla, Solicitud s, SubtipoValido? subtipo)
    {
        try
        {
            return regla.TipoValidacion switch
            {
                "FECHA_INICIO_IGUAL_FIN" => EvalCatFechaInicioIgualFin(s),
                "FECHA_DIA_SEMANA" => EvalCatFechaDiaSemana(regla, s),
                "AMOUNT_DEBE_SER_CERO" => EvalCatAmountDebeSerCero(s),
                "HORA_INICIO_OBLIGATORIA" => EvalCatHoraInicioObligatoria(s),
                "HORA_INICIO_NO_REQUERIDA" => EvalCatHoraInicioNoRequerida(s),
                "AMOUNT_MAX_HORAS" => EvalCatAmountMaxHoras(regla, s),
                "HORA_EN_RANGO" => EvalCatHoraEnRango(regla, s),
                "HORA_EN_RANGO_NOCTURNO" => EvalCatHoraEnRangoNocturno(regla, s),
                "FIN_SEMANA_REQUIERE_FESTIVO" => EvalCatFinSemanaRequiereFestivo(s, subtipo),
                "FESTIVO_EN_DIA_LABORAL" => EvalCatFestivoEnDiaLaboral(s, subtipo),
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Determina si un subtipo cuenta como "festivo" usando primero el flag
    /// canonico de BD (EsFestivo) y, si no esta marcado, un fallback textual
    /// con los tokens que aparecen realmente en los codigos GTOR:
    /// "FEST" (cubre FEST, FESTIVO, FESTIVA), "HOLIDAY".
    /// </summary>
    private static bool SubtipoEsFestivo(SubtipoValido? subtipo, string? codigoSubtipo)
    {
        if (subtipo?.EsFestivo == true) return true;
        if (string.IsNullOrWhiteSpace(codigoSubtipo)) return false;
        var codigo = codigoSubtipo.ToUpperInvariant();
        return codigo.Contains("FEST") || codigo.Contains("HOLIDAY");
    }

    /// <summary>
    /// Determina si un subtipo cubre fin de semana usando primero el flag
    /// canonico de BD (EsFinDeSemana) y luego tokens textuales comunes.
    /// </summary>
    private static bool SubtipoEsFinDeSemana(SubtipoValido? subtipo, string? codigoSubtipo)
    {
        if (subtipo?.EsFinDeSemana == true) return true;
        if (string.IsNullOrWhiteSpace(codigoSubtipo)) return false;
        var codigo = codigoSubtipo.ToUpperInvariant();
        return codigo.Contains("WEEKEND")
            || codigo.Contains("SATURDAY") || codigo.Contains("SABADO")
            || codigo.Contains("SUNDAY")   || codigo.Contains("DOMINGO");
    }

    /// <summary>
    /// ON_CALL: La fecha de inicio debe ser igual a la fecha de fin.
    /// </summary>
    private bool EvalCatFechaInicioIgualFin(Solicitud s)
    {
        if (s.detalles?.FechaInicio == null || s.detalles?.FechaFin == null)
            return false;
        return s.detalles.FechaInicio.Value.Date != s.detalles.FechaFin.Value.Date;
    }

    /// <summary>
    /// ON_CALL: La fecha debe caer en un dia de semana especifico (Parametro1 = "Monday", "Tuesday", etc.).
    /// </summary>
    private bool EvalCatFechaDiaSemana(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles?.FechaInicio == null || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;

        if (!Enum.TryParse<DayOfWeek>(regla.Parametro1, true, out var diaEsperado))
            return false;

        return s.detalles.FechaInicio.Value.DayOfWeek != diaEsperado;
    }

    /// <summary>
    /// ON_CALL: AmountInHours debe ser 0.
    /// </summary>
    private bool EvalCatAmountDebeSerCero(Solicitud s)
    {
        if (s.detalles == null)
            return false;
        return s.detalles.AmountInHours != 0;
    }

    /// <summary>
    /// INTERVENCION/SERV_TIME/HORAS_EXTRA: HoraInicio es obligatoria (no puede ser 00:00:00).
    /// </summary>
    private bool EvalCatHoraInicioObligatoria(Solicitud s)
    {
        if (s.detalles == null)
            return true;
        return s.detalles.HoraInicio == TimeSpan.Zero;
    }

    /// <summary>
    /// ON_CALL: HoraInicio no deberia tener valor (advertencia si != 00:00:00).
    /// </summary>
    private bool EvalCatHoraInicioNoRequerida(Solicitud s)
    {
        if (s.detalles == null)
            return false;
        return s.detalles.HoraInicio != TimeSpan.Zero;
    }

    /// <summary>
    /// INTERVENCION/EXTENSION_SERVICIO: AmountInHours no puede superar el maximo (Parametro1).
    /// </summary>
    private bool EvalCatAmountMaxHoras(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null)
            return false;
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal max))
            return false;
        return s.detalles.AmountInHours > max;
    }

    /// <summary>
    /// INTERVENCION DIA / SERV_TIME DIA / HORAS_EXTRA DIA:
    /// HoraInicio debe estar dentro del rango diurno (Parametro1=06:00, Parametro2=22:00).
    /// </summary>
    private bool EvalCatHoraEnRango(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null || s.detalles.HoraInicio == TimeSpan.Zero)
            return false; // Si no hay hora, no se evalua (otra regla lo valida)

        var hora = s.detalles.HoraInicio;

        if (!TimeSpan.TryParse(regla.Parametro1, out var inicio) ||
            !TimeSpan.TryParse(regla.Parametro2, out var fin))
            return false;

        // Rango diurno: hora >= inicio AND hora < fin
        return hora < inicio || hora >= fin;
    }

    /// <summary>
    /// INTERVENCION NOCHE / SERV_TIME NOCHE / HORAS_EXTRA NOCHE:
    /// HoraInicio debe estar dentro del rango nocturno (Parametro1=22:00, Parametro2=06:00).
    /// El rango nocturno cruza medianoche: hora >= 22:00 OR hora < 06:00.
    /// </summary>
    private bool EvalCatHoraEnRangoNocturno(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null || s.detalles.HoraInicio == TimeSpan.Zero)
            return false;

        var hora = s.detalles.HoraInicio;

        if (!TimeSpan.TryParse(regla.Parametro1, out var inicioNoche) ||
            !TimeSpan.TryParse(regla.Parametro2, out var finNoche))
            return false;

        // Rango nocturno cruza medianoche: valido si hora >= inicioNoche OR hora < finNoche
        bool enRango = hora >= inicioNoche || hora < finNoche;
        return !enRango;
    }

    /// <summary>
    /// INTERVENCION: Si la fecha cae en fin de semana, el subtipo debe estar
    /// marcado como festivo o de fin de semana. Usa EsFestivo/EsFinDeSemana
    /// como fuente de verdad y cae al fallback textual si no estan marcados.
    /// </summary>
    private bool EvalCatFinSemanaRequiereFestivo(Solicitud s, SubtipoValido? subtipo)
    {
        if (s.detalles?.FechaInicio == null)
            return false;

        var dia = s.detalles.FechaInicio.Value.DayOfWeek;
        bool fechaEsFinDeSemana = dia == DayOfWeek.Saturday || dia == DayOfWeek.Sunday;
        if (!fechaEsFinDeSemana)
            return false;

        var codigoSubtipo = s.SubtipoObj?.Codigo;
        // Aceptable si el subtipo es festivo O si ya esta marcado como de fin de semana
        if (SubtipoEsFestivo(subtipo, codigoSubtipo)) return false;
        if (SubtipoEsFinDeSemana(subtipo, codigoSubtipo)) return false;
        return true;
    }

    /// <summary>
    /// SERV_TIME: Si el subtipo indica festivo, la fecha no deberia caer en dia laboral.
    /// </summary>
    private bool EvalCatFestivoEnDiaLaboral(Solicitud s, SubtipoValido? subtipo)
    {
        if (s.detalles?.FechaInicio == null)
            return false;

        var codigoSubtipo = s.SubtipoObj?.Codigo;
        if (!SubtipoEsFestivo(subtipo, codigoSubtipo))
            return false;

        var dia = s.detalles.FechaInicio.Value.DayOfWeek;
        return dia >= DayOfWeek.Monday && dia <= DayOfWeek.Friday;
    }
    

    // =========================================================================
    // FALLBACK PARSERS: Extraen categoria y turno del nombre del subtipo
    // cuando no estan clasificados en la BD.
    // =========================================================================

    /// <summary>
    /// Intenta determinar la categoria de un subtipo analizando palabras clave en su nombre.
    /// Se usa como fallback cuando SubtiposValidos.Categoria es NULL.
    /// </summary>
    private static string? ParsearCategoriaFallback(string subtipo)
    {
        if (string.IsNullOrWhiteSpace(subtipo))
            return null;

        var upper = subtipo.ToUpperInvariant();

        // Orden de prioridad: mas especifico primero
        if (upper.Contains("ON CALL") || upper.Contains("ON-CALL") || upper.Contains("ONCALL"))
            return "ON_CALL";
        if (upper.Contains("INTERV"))
            return "INTERVENCION";
        if (upper.Contains("SERV") && upper.Contains("TIME"))
            return "SERV_TIME";
        if (upper.Contains("EXTRA") || upper.Contains("OVERTIME"))
            return "HORAS_EXTRA";
        if (upper.Contains("EXTENSION") || upper.Contains("EXT SERV") || upper.Contains("EXT.SERV"))
            return "EXTENSION_SERVICIO";
        if (upper.Contains("NOCTURN"))
            return "NOCTURNIDAD";
        if (upper.Contains("AUSENCIA") || upper.Contains("ABSENCE"))
            return "AUSENCIA";

        return null; // No se pudo clasificar
    }

    /// <summary>
    /// Intenta determinar el turno (DIA/NOCHE) analizando palabras clave en el nombre del subtipo.
    /// Se usa como fallback cuando SubtiposValidos.Turno es NULL.
    /// </summary>
    private static string? ParsearTurnoFallback(string subtipo)
    {
        if (string.IsNullOrWhiteSpace(subtipo))
            return null;

        var upper = subtipo.ToUpperInvariant();

        if (upper.Contains("NIGHT") || upper.Contains("NOCHE") || upper.Contains("NOCTUR"))
            return "NOCHE";
        if (upper.Contains("DAY") || upper.Contains("DIA"))
            return "DIA";

        return null; // No se pudo determinar
    }

    /// <summary>
    /// Valida el campo CommentsNotes aplicando las reglas almacenadas en la tabla
    /// ReglasComentario. La logica del motor sigue siendo conditional (CMT-002..004
    /// dependen del resultado de CMT-001/CMT-002), pero los codigos, mensajes,
    /// severidades y prefijos de codigo se externalizan a la BD.
    /// </summary>
    public async Task<List<ValidationError>> ValidarAsync_Comment(Solicitud s)
    {
        var errores = new List<ValidationError>();

        var reglas = await _reglaComentarioDAO.ObtenerReglasActivasAsync();
        if (reglas.Count == 0)
            return errores;

        var texto = s.detalles?.CommentsNotes ?? string.Empty;
        bool textoVacio = string.IsNullOrWhiteSpace(texto);

        // Prefijos validos para el codigo (ej: "ES1-|PT1") los toma de la regla
        // COMMENT_PREFIJO_CODIGO. De este modo se pueden agregar/quitar prefijos
        // en BD sin modificar el codigo.
        var prefijosCodigo = reglas
            .FirstOrDefault(r => r.TipoValidacion == "COMMENT_PREFIJO_CODIGO")?.Parametro1;

        string? codigoEncontrado = null;
        string? empresaEncontrada = null;
        string[] palabrasComentario = Array.Empty<string>();

        if (!textoVacio)
        {
            var palabras = texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (!string.IsNullOrWhiteSpace(prefijosCodigo))
            {
                var prefs = prefijosCodigo.Split('|', StringSplitOptions.RemoveEmptyEntries);
                codigoEncontrado = palabras.FirstOrDefault(
                    p => prefs.Any(pr => p.StartsWith(pr, StringComparison.OrdinalIgnoreCase)));
            }

            // Detectar empresa de la base de datos (dbo.EmpresasValidas)
            empresaEncontrada = await _empresaDAO.ObtenerEmpresaEncontradaAsync(texto);

            // Calcular palabras descriptivas: excluir codigo y nombre de empresa
            var textoLimpio = texto;
            if (codigoEncontrado != null)
                textoLimpio = textoLimpio.Replace(codigoEncontrado, "", StringComparison.OrdinalIgnoreCase);

            if (empresaEncontrada != null)
            {
                var idx = textoLimpio.IndexOf(empresaEncontrada, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                    textoLimpio = textoLimpio.Remove(idx, empresaEncontrada.Length);
            }

            palabrasComentario = textoLimpio
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Where(p => p.Any(char.IsLetterOrDigit))
                .ToArray();
        }

        foreach (var regla in reglas)
        {
            bool falla = regla.TipoValidacion switch
            {
                // CommentsNotes vacio
                "COMMENT_OBLIGATORIO" => textoVacio,

                // No se encontro un token con alguno de los prefijos validos.
                // Solo aplica si hay texto (si esta vacio ya lo reporta COMMENT_OBLIGATORIO).
                "COMMENT_PREFIJO_CODIGO" => !textoVacio && codigoEncontrado == null,

                // No se detecta empresa de la lista maestra.
                // Solo se evalua cuando hay codigo (replicando la logica original).
                "COMMENT_EMPRESA_VALIDA" => !textoVacio && codigoEncontrado != null && empresaEncontrada == null,

                // No queda comentario descriptivo tras quitar codigo y empresa.
                "COMMENT_DESCRIPCION_REQUERIDA" => !textoVacio && codigoEncontrado != null && palabrasComentario.Length == 0,

                _ => false
            };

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

}
