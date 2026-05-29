using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory; // NUEVO: Para la caché
using Microsoft.Extensions.Logging; // NUEVO: Para el logging

namespace ProyectoExcel.Services;

/// <summary>
/// Motor de validacion de solicitudes. Corazon de la logica de negocio: dada
/// una <see cref="Solicitud"/>, la evalua contra las tres familias de reglas
/// (generales, por categoria de subtipo, y de comentarios via API NLP) y
/// devuelve una lista de <see cref="ValidationError"/>.
///
/// PUNTOS CLAVE:
///  - Cachea listas de reglas (10 min) y resultados NLP por hash de comentario
///    via <see cref="IMemoryCache"/>. Se invalidan por <see cref="CacheInvalidator"/>
///    en cuanto se modifica una regla, sin esperar al TTL.
///  - Llama al API Python (<c>ApiComentario:BaseUrl</c>) con timeout de 5s
///    via <see cref="HttpClient"/> inyectado. Si el API cae, las reglas de
///    comentario se reportan como degradadas, NO fallan la validacion entera.
///  - Resuelve campos del modelo Solicitud por path dinamico
///    (<c>ObtenerValor("detalles.AmountInHours")</c>) para que las reglas
///    se definan en BD sin necesidad de recompilar.
/// </summary>
public class Validador_solicitud
{


    private readonly ReglaValidacionDAO _reglaDAO;
    private readonly SubtipoValidoDAO _subtipoDAO;
    private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
    private readonly EmpresaValidaDAO _empresaDAO;
    private readonly ManagerDAO _managerDAO;
    private readonly CodigoDePagoDAO _codigoDePagoDAO;
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly ILogger<Validador_solicitud> _logger;
    private readonly CacheInvalidator _invalidator;

    private readonly ReglaComentarioDAO _reglaComentarioDAO;
    private readonly ProyectoClienteDAO _proyectoDAO;

    public Validador_solicitud(
        ReglaValidacionDAO reglaDAO,
        SubtipoValidoDAO subtipoDAO,
        ReglaCategoriaDAO reglaCategoriaDAO,
        EmpresaValidaDAO empresaDAO,
        ManagerDAO managerDAO,
        CodigoDePagoDAO codigoDePagoDAO,
        ReglaComentarioDAO reglaComentarioDAO,
        HttpClient httpClient,
        IMemoryCache cache,
        ILogger<Validador_solicitud> logger,
        CacheInvalidator invalidator,
        ProyectoClienteDAO proyectoDAO)
    {
        _reglaDAO = reglaDAO;
        _subtipoDAO = subtipoDAO;
        _reglaCategoriaDAO = reglaCategoriaDAO;
        _empresaDAO = empresaDAO;
        _managerDAO = managerDAO;
        _codigoDePagoDAO = codigoDePagoDAO;
        _httpClient = httpClient;

        _invalidator = invalidator;
        _cache = cache; // Asignarlo
        _reglaComentarioDAO = reglaComentarioDAO;
        _logger = logger; // Asignar logger
        _proyectoDAO = proyectoDAO;

    }

    public async Task<List<ValidationError>> ValidarAsync(Solicitud s)
    {
        var errores = new List<ValidationError>();

        // =========================================================
        // CACHÉ: Evita consultar la base de datos 500 veces seguidas
        // =========================================================
        var reglas = await _cache.GetOrCreateAsync("ReglasGenericas", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            // Cualquier write en una regla general dispara InvalidateRules()
            // y evicta esta entrada inmediatamente, sin esperar al TTL.
            entry.AddExpirationToken(_invalidator.RulesToken);
            return await _reglaDAO.ObtenerReglasActivasAsync();
        }) ?? new List<ReglaValidacion>();

        var subtiposValidos = await _cache.GetOrCreateAsync("SubtiposActivos", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await _subtipoDAO.ObtenerSubtiposActivosAsync();
        }) ?? new HashSet<string>();

        // Cargamos los catalogos de Managers y CodigosDePago en cache para
        // poder evaluar las reglas MANAGER_VALIDO y CODIGO_PAGO_VALIDO sin
        // pegar a la BD en cada fila.
        var managersValidos = await _cache.GetOrCreateAsync("ManagersActivos", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.AddExpirationToken(_invalidator.RulesToken);
            var todos = await _managerDAO.ObtenerTodosAsync();
            return new HashSet<string>(
                todos.Select(m => m.ManagerName ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);
        }) ?? new HashSet<string>();

        var codigosPagoValidos = await _cache.GetOrCreateAsync("CodigosPagoActivos", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.AddExpirationToken(_invalidator.RulesToken);
            var todos = await _codigoDePagoDAO.ObtenerTodosAsync();
            return new HashSet<string>(
                todos.Select(c => c.Codigo ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);
        }) ?? new HashSet<string>();

        foreach (var regla in reglas)
        {
            bool falla = EvaluarRegla(regla, s, subtiposValidos, managersValidos, codigosPagoValidos);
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

        var codigoSubtipo = s.SubtipoObj?.Codigo;

        if (!string.IsNullOrWhiteSpace(codigoSubtipo))
        {
            var subtipo = await _cache.GetOrCreateAsync($"Subtipo_{codigoSubtipo}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return await _subtipoDAO.ObtenerSubtipoAsync(codigoSubtipo);
            });

            var categoria = subtipo?.Categoria ?? ParsearCategoriaFallback(codigoSubtipo);
            var turno = subtipo?.Turno ?? ParsearTurnoFallback(codigoSubtipo);

            if (!string.IsNullOrEmpty(categoria))
            {
                var reglasCategoria = await _cache.GetOrCreateAsync($"ReglasCat_{categoria}", async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                    entry.AddExpirationToken(_invalidator.RulesToken);
                    return await _reglaCategoriaDAO.ObtenerReglasPorCategoriaAsync(categoria);
                }) ?? new List<ReglaCategoria>();

                foreach (var regla in reglasCategoria)
                {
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



        return errores;
    }

    public List<ValidationError> Validar(Solicitud s)
    {
        return ValidarAsync(s).GetAwaiter().GetResult();
    }

    private bool EvaluarRegla(
        ReglaValidacion regla,
        Solicitud s,
        HashSet<string> subtiposValidos,
        HashSet<string> managersValidos,
        HashSet<string> codigosPagoValidos)
    {
        try
        {
            return regla.TipoValidacion switch
            {
                // Números
                "FORMATO_NUMERO_MENOR_QUE" => EvalNumeroMenorQue(regla, s),
                "FORMATO_NUMERO_MAYOR_QUE" => EvalNumeroMayorQue(regla, s),
                "FORMATO_MULTIPLO" => EvalMultiplo(regla, s),

                // Textos
                "FORMATO_SOLO_DIGITOS" => EvalSoloDigitos(regla, s),
                "FORMATO_CAMPO_CONTIENE" => EvalCampoContiene(regla, s),
                "FORMATO_LONGITUD_MAX" => EvalLongitudMax(regla, s),
                "FORMATO_LONGITUD_MINIMA" => EvalLongitudMinima(regla, s),

                // Fechas
                "FORMATO_FECHA_ANTERIOR_A_CAMPO" => EvalFechaAnteriorACampo(regla, s),
                "FORMATO_FECHA_POSTERIOR_A_CAMPO" => EvalFechaPosteriorACampo(regla, s),
                "FORMATO_FECHA_MENOR_QUE" => EvalFechaMenorQue(regla, s),
                "FORMATO_FECHA_MAYOR_QUE" => EvalFechaMayorQue(regla, s),

                // Todos
                "FORMATO_VALOR_IGUAL" => EvalValorIgual(regla, s),

                // Catalogos: comprueban que el valor exista en el catalogo
                // correspondiente. Cuando fallan, el orquestador IA propone
                // una correccion via fuzzy/embeddings/clasificador.
                "SUBTIPO_VALIDO" => EvalSubtipoEnCatalogo(s, subtiposValidos),
                "MANAGER_VALIDO" => EvalManagerEnCatalogo(s, managersValidos),
                "CODIGO_PAGO_VALIDO" => EvalCodigoPagoEnCatalogo(s, codigosPagoValidos),

                _ => false
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Fallo evaluando regla {Codigo} ({Tipo}) para solicitud {IdSolicitud}",
                regla.Codigo, regla.TipoValidacion, s.IdSolicitud);
            return false;
        }
    }

    // ==========================================
    // MÉTODOS DE VALIDACIÓN
    // Retornan TRUE si la regla FALLA (hay error)
    // ==========================================

    // Catalogo de subtipos: falla si el codigo no esta en SubtiposValidos
    // con Activo=1. Solo dispara si hay codigo (no fallamos por subtipo vacio,
    // de eso se ocupa la regla de obligatorio cuando se reactive).
    private bool EvalSubtipoEnCatalogo(Solicitud s, HashSet<string> subtiposValidos)
    {
        var codigo = s.SubtipoObj?.Codigo;
        if (string.IsNullOrWhiteSpace(codigo)) return false;
        return !subtiposValidos.Contains(codigo);
    }

    // Catalogo de managers: falla si el ManagerName no esta en la tabla Managers.
    // Es lo que dispara la sugerencia IA para typos tipicos
    // ("Estaun Munos" -> "Estaun Munoz, Carlos").
    private bool EvalManagerEnCatalogo(Solicitud s, HashSet<string> managersValidos)
    {
        var nombre = s.Manager?.ManagerName;
        if (string.IsNullOrWhiteSpace(nombre)) return false;
        return !managersValidos.Contains(nombre);
    }

    // Catalogo de codigos de pago: falla si el codigo no esta en CodigosDePago.
    // El clasificador (capa 3) puede sugerirlo desde el subtipo con muy alta
    // confianza si el contexto es claro.
    private bool EvalCodigoPagoEnCatalogo(Solicitud s, HashSet<string> codigosPagoValidos)
    {
        var codigo = s.detalles?.CodigoDePagoObj?.Codigo;
        if (string.IsNullOrWhiteSpace(codigo)) return false;
        return !codigosPagoValidos.Contains(codigo);
    }

    // La regla exige que el valor sea MENOR que Parametro1. Falla si es >=
    private bool EvalNumeroMenorQue(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal limite))
            return false;

        if (valor is decimal decVal)
            return decVal >= limite;
        if (valor is int intVal)
            return intVal >= limite;
        return false;
    }

    // La regla exige que el valor sea MAYOR que Parametro1. Falla si es <=
    private bool EvalNumeroMayorQue(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal limite))
            return false;

        if (valor is decimal decVal)
            return decVal <= limite;
        if (valor is int intVal)
            return intVal <= limite;
        return false;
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

    // La regla exige que el texto SOLO contenga dígitos. Falla si hay letras o símbolos.
    private bool EvalSoloDigitos(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; // Si está vacío se ignora (las validaciones de requerido van por otro lado)

        // Falla si NO todos los caracteres son dígitos
        return !valor.All(char.IsDigit);
    }

    // La regla exige que el campo contenga el texto de Parametro1. Falla si no lo contiene.
    private bool EvalCampoContiene(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor) || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;

        return !valor.Contains(regla.Parametro1, StringComparison.OrdinalIgnoreCase);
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

    private bool EvalLongitudMinima(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false;
        if (!int.TryParse(regla.Parametro1, out int minLen))
            return false;
        return valor.Length < minLen;
    }

    // La regla exige que valorFecha sea ANTERIOR a valorRef. Falla si es MAYOR o IGUAL (>=)
    private bool EvalFechaAnteriorACampo(ReglaValidacion regla, Solicitud s)
    {
        var valorFecha = ObtenerFecha(regla.CampoRuta, s);
        var valorRef = ObtenerFecha(regla.Parametro1!, s);

        if (valorFecha == null || valorRef == null)
            return false;
        if (valorFecha.Value == DateTime.MinValue || valorRef.Value == DateTime.MinValue)
            return false;

        return valorFecha.Value > valorRef.Value;
    }

    // La regla exige que valorFecha sea POSTERIOR a valorRef. Falla si es MENOR o IGUAL (<=)
    private bool EvalFechaPosteriorACampo(ReglaValidacion regla, Solicitud s)
    {
        var valorFecha = ObtenerFecha(regla.CampoRuta, s);
        var valorRef = ObtenerFecha(regla.Parametro1!, s);

        if (valorFecha == null || valorRef == null)
            return false;
        if (valorFecha.Value == DateTime.MinValue || valorRef.Value == DateTime.MinValue)
            return false;

        return valorFecha.Value < valorRef.Value;
    }

    // La fecha debe ser MENOR que la fecha indicada en Parametro1. Falla si es >=
    private bool EvalFechaMenorQue(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;
        if (!DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime limite))
            return false;

        return fecha.Value >= limite;
    }

    // La fecha debe ser MAYOR que la fecha indicada en Parametro1. Falla si es <=
    private bool EvalFechaMayorQue(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;
        if (!DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime limite))
            return false;

        return fecha.Value <= limite;
    }

    private bool EvalValorIgual(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor) || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;
        return string.Equals(valor.Trim(), regla.Parametro1.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private object? ObtenerValor(string campoRuta, Solicitud s)
    {
        if (string.IsNullOrWhiteSpace(campoRuta))
            return null;

        return campoRuta switch
        {
            "IdSolicitud" => s.IdSolicitud,
            "IdEmpleado" => s.IdEmpleado,
            "ManagerID" => s.ManagerID,
            "RequestType" => s.RequestType,
            "RequestSubtype" => s.SubtipoObj?.Codigo, // Corregido: añado el null condicional (?) para evitar nulos
            "DateCreated" => s.DateCreated,
            "DateFirstSubmitted" => s.DateFirstSubmitted,
            "DaysSinceFirstSubmission" => s.DaysSinceFirstSubmission,
            "CurrentRequestStatus" => s.CurrentRequestStatusObj?.Nombre,
            "CurrentRequestStatusDate" => s.CurrentRequestStatusDate,
            "CurrentRequestStatusDesc" => s.CurrentRequestStatusDesc,
            "Validada" => s.Validada,
            "Empleado.NombreEmpleado" => s.Empleado?.NombreEmpleado,
            "Empleado.EmployeeEmail" => s.Empleado?.EmployeeEmail,
            "Empleado.CurrentEmployeePayrule" => s.Empleado?.CurrentEmployeePayrule,
            "Empleado.CurrentEmployeeAccrualProfile" => s.Empleado?.CurrentEmployeeAccrualProfile,
            "Manager.ManagerName" => s.Manager?.ManagerName,
            "Manager.ManagerEmail" => s.Manager?.ManagerEmail,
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

    //METODOS

    private bool EvalCatFechaInicioIgualFin(Solicitud s)
    {
        if (s.detalles?.FechaInicio == null || s.detalles?.FechaFin == null)
            return false;
        return s.detalles.FechaInicio.Value.Date != s.detalles.FechaFin.Value.Date;
    }

    private bool EvalCatFechaDiaSemana(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles?.FechaInicio == null || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;

        if (!Enum.TryParse<DayOfWeek>(regla.Parametro1, true, out var diaEsperado))
            return false;

        return s.detalles.FechaInicio.Value.DayOfWeek != diaEsperado;
    }

    private bool EvalCatAmountDebeSerCero(Solicitud s)
    {
        if (s.detalles == null)
            return false;
        return s.detalles.AmountInHours != 0;
    }

    private bool EvalCatHoraInicioObligatoria(Solicitud s)
    {
        if (s.detalles == null)
            return true;
        return (s.detalles.HoraInicio ?? TimeSpan.Zero) == TimeSpan.Zero;
    }

    private bool EvalCatHoraInicioNoRequerida(Solicitud s)
    {
        if (s.detalles == null)
            return false;
        return (s.detalles.HoraInicio ?? TimeSpan.Zero) != TimeSpan.Zero;
    }

    private bool EvalCatAmountMaxHoras(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null)
            return false;
        if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal max))
            return false;
        return s.detalles.AmountInHours > max;
    }

    private bool EvalCatHoraEnRango(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null || (s.detalles.HoraInicio ?? TimeSpan.Zero) == TimeSpan.Zero)
            return false;

        var hora = s.detalles.HoraInicio!.Value;

        if (!TimeSpan.TryParse(regla.Parametro1, out var inicio) ||
            !TimeSpan.TryParse(regla.Parametro2, out var fin))
            return false;

        return hora < inicio || hora >= fin;
    }

    private bool EvalCatHoraEnRangoNocturno(ReglaCategoria regla, Solicitud s)
    {
        if (s.detalles == null || (s.detalles.HoraInicio ?? TimeSpan.Zero) == TimeSpan.Zero)
            return false;

        var hora = s.detalles.HoraInicio!.Value;

        if (!TimeSpan.TryParse(regla.Parametro1, out var inicioNoche) ||
            !TimeSpan.TryParse(regla.Parametro2, out var finNoche))
            return false;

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


    //AUXILIARES
    private static bool SubtipoEsFestivo(SubtipoValido? subtipo, string? codigoSubtipo)
    {
        if (subtipo?.EsFestivo == true) return true;
        if (string.IsNullOrWhiteSpace(codigoSubtipo)) return false;
        var codigo = codigoSubtipo.ToUpperInvariant();
        return codigo.Contains("FEST") || codigo.Contains("HOLIDAY");
    }


    private static bool SubtipoEsFinDeSemana(SubtipoValido? subtipo, string? codigoSubtipo)
    {
        if (subtipo?.EsFinDeSemana == true) return true;
        if (string.IsNullOrWhiteSpace(codigoSubtipo)) return false;
        var codigo = codigoSubtipo.ToUpperInvariant();
        return codigo.Contains("WEEKEND")
            || codigo.Contains("SATURDAY") || codigo.Contains("SABADO")
            || codigo.Contains("SUNDAY") || codigo.Contains("DOMINGO");
    }

    private static string? ParsearCategoriaFallback(string subtipo)
    {
        if (string.IsNullOrWhiteSpace(subtipo))
            return null;

        var upper = subtipo.ToUpperInvariant();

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

        return null;
    }

    private static string? ParsearTurnoFallback(string subtipo)
    {
        if (string.IsNullOrWhiteSpace(subtipo))
            return null;

        var upper = subtipo.ToUpperInvariant();

        if (upper.Contains("NIGHT") || upper.Contains("NOCHE") || upper.Contains("NOCTUR"))
            return "NOCHE";
        if (upper.Contains("DAY") || upper.Contains("DIA"))
            return "DIA";

        return null;
    }



    //-----------------
    // COMENTARIOS
    //__________________

    private List<ValidationError> EvaluarListaReglasComentario(
    Solicitud s,
    ExtraccionResultado? iaResult,
    List<ReglaComentario> reglas,
    List<string> empresasValidasNormalizadas,
    Dictionary<string, bool> estadoProyectos) 
    {
        var errores = new List<ValidationError>();

        foreach (var regla in reglas)
        {
            // 2. SE LO PASAMOS HACIA ABAJO A EvaluarReglaComentario
            bool falla = EvaluarReglaComentario(regla, s, iaResult, empresasValidasNormalizadas, estadoProyectos);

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

                // Si es obligatoria y falla, paramos de evaluar el resto
                if (regla.TipoValidacion?.Trim() == "COMMENT_OBLIGATORIO")
                    break;
            }
        }

        return errores;
    }

    // =========================================================================
    // EVALUACIÓN DE REGLAS DE COMENTARIO 
    // Cada método retorna true si la regla FALLA seagregar error
    // =========================================================================
    private bool EvaluarReglaComentario(ReglaComentario regla, Solicitud s, ExtraccionResultado? iaResult, List<string> empresasValidasNormalizadas, Dictionary<string, bool> estadoProyectos)
    {
        try
        {
            return regla.TipoValidacion?.Trim() switch
            {
                "COMMENT_OBLIGATORIO" => EvalCmtObligatorio(s),
                "COMMENT_PREFIJO_CODIGO" => EvalCmtPrefijoCodigo(regla, iaResult),
                "COMMENT_EMPRESA_VALIDA" => EvalCmtEmpresaValida(iaResult, empresasValidasNormalizadas),
                "COMMENT_DESCRIPCION_REQUERIDA" => EvalCmtDescripcionRequerida(regla, iaResult),
                "COMMENT_CONTIENE" => EvalCmtContiene(regla, s),
                "COMMENT_NO_CONTIENE" => EvalCmtNoContiene(regla, s),
                "COMMENT_CODIGO_EXISTE" => EvalCmtCodigoExiste(regla, iaResult, estadoProyectos),
                "COMMENT_CODIGO_ACTIVO" => EvalCmtCodigoActivo(regla, iaResult, estadoProyectos),
                _ => false
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fallo evaluando regla {Codigo} ({Tipo}) para solicitud {IdSolicitud}",
                regla.Codigo, regla.TipoValidacion, s.IdSolicitud);
            return false;
        }
    }

    // MÉTODOS ESPECÍFICOS DE COMENTARIOS

    private bool EvalCmtObligatorio(Solicitud s)
    {
        var texto = s.detalles?.CommentsNotes;
        return string.IsNullOrWhiteSpace(texto);
    }

    private bool EvalCmtPrefijoCodigo(ReglaComentario regla, ExtraccionResultado? iaResult)
    {
        // El código que la IA ha conseguido aislar del comentario
        var codigoDetectado = iaResult?.Codigo?.Trim() ?? string.Empty;

        // El patrón o prefijo configurado en la base de datos 
        var patron = regla.Parametro1?.Trim() ?? string.Empty;

        // Si la IA no ha detectado ningún código en el texto, la regla falla (true)
        if (string.IsNullOrEmpty(codigoDetectado))
            return true;

        //TRUE (falla) 
        // FALSE (pasa) 
        return !Regex.IsMatch(codigoDetectado, patron, RegexOptions.IgnoreCase);
    }

    private bool EvalCmtEmpresaValida(ExtraccionResultado? iaResult, List<string> empresasValidasNormalizadas)
    {
        if (iaResult == null || string.IsNullOrWhiteSpace(iaResult.Empresa))
            return true;

        var empAI = iaResult.Empresa.Replace(" ", "").ToLower();

        bool esValida = empresasValidasNormalizadas.Contains(empAI) ||
                        empresasValidasNormalizadas.Any(v => empAI.Contains(v)) ||
                        empresasValidasNormalizadas.Any(v => v.Contains(empAI));

        return !esValida;
    }

    private bool EvalCmtDescripcionRequerida(ReglaComentario regla, ExtraccionResultado? iaResult)
    {
        var p1 = regla.Parametro1?.Trim() ?? string.Empty;

        // Si no hay un número válido en la base de datos, no evaluamos la regla (retornamos false)
        if (!int.TryParse(p1, out int minLen))
            return false;

        var desc = iaResult?.Comentario ?? string.Empty;

        return string.IsNullOrWhiteSpace(desc) || desc.Trim().Length < minLen;
    }


    private bool EvalCmtContiene(ReglaComentario regla, Solicitud s)
    {
        var texto = s.detalles?.CommentsNotes ?? string.Empty;
        var fraseRequerida = regla.Parametro1?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(fraseRequerida))
            return false;

        return !texto.Contains(fraseRequerida, StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalCmtNoContiene(ReglaComentario regla, Solicitud s)
    {
        var texto = s.detalles?.CommentsNotes ?? string.Empty;
        var palabraProhibida = regla.Parametro1?.Trim() ?? string.Empty;

        // Si la regla está mal configurada y no tiene parámetro, no fallamos
        if (string.IsNullOrWhiteSpace(palabraProhibida))
            return false;

        // Falla (retorna true) si el comentario SÍ contiene la palabra o frase prohibida.
        return texto.Contains(palabraProhibida, StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalCmtCodigoExiste(ReglaComentario regla, ExtraccionResultado? iaResult, Dictionary<string, bool> estadoProyectos)
    {
        var codigoDetectado = iaResult?.Codigo?.Trim().ToUpperInvariant() ?? string.Empty;

        if (string.IsNullOrEmpty(codigoDetectado))
            return true; // Falla porque ni siquiera detectó un código

        // Falla si el diccionario NO contiene esta clave
        return !estadoProyectos.ContainsKey(codigoDetectado);
    }

    private bool EvalCmtCodigoActivo(ReglaComentario regla, ExtraccionResultado? iaResult, Dictionary<string, bool> estadoProyectos)
    {
        var codigoDetectado = iaResult?.Codigo?.Trim().ToUpperInvariant() ?? string.Empty;

        // Buscamos el código en el diccionario. 
        // Si existe, comprobamos su estado.
        if (estadoProyectos.TryGetValue(codigoDetectado, out bool activo))
        {
            return !activo; // Falla (true) si activo es false
        }

        return false;
    }

    // =========================================================================
    // MÉTODOS PÚBLICOS CONSUMIDOS POR EL CONTROLADOR
    // =========================================================================
    public async Task<Dictionary<int, List<ValidationError>>> ValidarComentariosLoteAsync(List<Solicitud> solicitudes)
    {
        var resultados = new Dictionary<int, List<ValidationError>>();
        var listaComentarios = new List<string>();
        var solicitudesConComentarioValidable = new List<Solicitud>();

        // 1. Pre-procesamiento: Limpiar resultados y preparar datos para la IA
        foreach (var s in solicitudes)
        {
            resultados[s.IdSolicitud] = new List<ValidationError>();

         

            solicitudesConComentarioValidable.Add(s);
            listaComentarios.Add(s.detalles?.CommentsNotes ?? string.Empty);
        }

        if (!listaComentarios.Any()) return resultados;

        // 2. Llamada a la IA (en lote)
        var requestPayload = new { comentarios = listaComentarios };
        List<ExtraccionResultado>? extraccionesIA = null;

        try
        {
            var response = await _httpClient.PostAsJsonAsync("/extraer-todo-lote", requestPayload);
            if (response.IsSuccessStatusCode)
            {
                extraccionesIA = await response.Content.ReadFromJsonAsync<List<ExtraccionResultado>>();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error en IA: {ex.Message}");
        }

        // 3. Obtener todas las reglas de comentarios activas y empresas
        var reglasTotales = await _reglaComentarioDAO.ObtenerReglasActivasAsync();
        var empresasValidas = await _empresaDAO.ObtenerTodasAsync();
        var empresasValidasNormalizadas = empresasValidas.Select(v => v.Replace(" ", "").ToLower()).ToList();
        var estadoProyectos = await ObtenerEstadoProyectosAsync();

        // 4. Evaluación de cada solicitud
        for (int i = 0; i < solicitudesConComentarioValidable.Count; i++)
        {
            var s = solicitudesConComentarioValidable[i];
            var iaInfo = (extraccionesIA != null && i < extraccionesIA.Count) ? extraccionesIA[i] : null;

            // --- Identificar Categoría de la Solicitud ---
            string? categoriaS = null;
            var codigoSubtipo = s.SubtipoObj?.Codigo;

            if (!string.IsNullOrWhiteSpace(codigoSubtipo))
            {
                // Reutilizamos la lógica de caché de categorías
                var subtipo = await _cache.GetOrCreateAsync($"Subtipo_{codigoSubtipo}", async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                    return await _subtipoDAO.ObtenerSubtipoAsync(codigoSubtipo);
                });

                categoriaS = subtipo?.Categoria ?? ParsearCategoriaFallback(codigoSubtipo);
            }

            // --- Filtrar Reglas Aplicables ---
            // Aplicamos la regla si: 
            // a) La regla es Global (Categoria es null o vacío)
            // b) La regla coincide con la categoría de la solicitud actual
            var reglasFiltradas = reglasTotales.Where(r =>
                string.IsNullOrWhiteSpace(r.categoria) ||
                (categoriaS != null && string.Equals(r.categoria, categoriaS, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            // Evaluar
            // Evaluar
            var erroresCmt = EvaluarListaReglasComentario(s, iaInfo, reglasFiltradas, empresasValidasNormalizadas, estadoProyectos);
            resultados[s.IdSolicitud].AddRange(erroresCmt);
        }

        return resultados;
    }

    public async Task<List<ValidationError>> ValidarComentarioIndividualAsync(Solicitud s)
    {
       

        var textoComentario = s.detalles?.CommentsNotes ?? string.Empty;
        var cacheKey = "CmtIA_" + textoComentario.GetHashCode().ToString("X");

        // 1. Obtener resultado de la IA
        var extraccionIA = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            try
            {
                var requestPayload = new { comentarios = new List<string> { textoComentario } };
                var response = await _httpClient.PostAsJsonAsync("/extraer-todo-lote", requestPayload);

                if (response.IsSuccessStatusCode)
                {
                    var lista = await response.Content.ReadFromJsonAsync<List<ExtraccionResultado>>();
                    return lista?.FirstOrDefault();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error conectando con API de IA para Id {Id}", s.IdSolicitud);
            }
            return null;
        });

        // 2. Obtener la Categoría de la solicitud actual
        string? categoriaS = null;
        var codigoSubtipo = s.SubtipoObj?.Codigo;

        if (!string.IsNullOrWhiteSpace(codigoSubtipo))
        {
            var subtipo = await _cache.GetOrCreateAsync($"Subtipo_{codigoSubtipo}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return await _subtipoDAO.ObtenerSubtipoAsync(codigoSubtipo);
            });

            categoriaS = subtipo?.Categoria ?? ParsearCategoriaFallback(codigoSubtipo);
        }

        // 3. Ejecutar validación C# con las reglas filtradas
        var reglasTotales = await _reglaComentarioDAO.ObtenerReglasActivasAsync();
        var empresasValidas = await _empresaDAO.ObtenerTodasAsync();
        var empresasValidasNormalizadas = empresasValidas.Select(v => v.Replace(" ", "").ToLower()).ToList();
        var estadoProyectos = await ObtenerEstadoProyectosAsync();

        // Filtramos igual que en lote
        var reglasAplicables = reglasTotales.Where(r =>
            string.IsNullOrWhiteSpace(r.categoria) ||
            r.categoria.Equals(categoriaS, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        return EvaluarListaReglasComentario(s, extraccionIA, reglasAplicables, empresasValidasNormalizadas, estadoProyectos);
    }

    private async Task<Dictionary<string, bool>> ObtenerEstadoProyectosAsync()
    {
        return await _cache.GetOrCreateAsync("EstadoProyectos", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var todos = await _proyectoDAO.ObtenerTodosAsync();

            return todos.GroupBy(p => p.CodigoCompleto.Trim().ToUpperInvariant())
                        .ToDictionary(g => g.Key, g => g.First().Activo);
        }) ?? new Dictionary<string, bool>();
    }



}
