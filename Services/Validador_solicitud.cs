using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory; // NUEVO: Para la caché
using Microsoft.Extensions.Logging;

namespace ProyectoExcel.Services;

public class Validador_solicitud
{
    private readonly ReglaValidacionDAO _reglaDAO;
    private readonly SubtipoValidoDAO _subtipoDAO;
    private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
    private readonly EmpresaValidaDAO _empresaDAO;
    private readonly ReglaComentarioDAO _reglaComentarioDAO;
    private readonly PrefijoEmpresaDAO _prefijoDAO;
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache; // NUEVO: Motor de Caché
    private readonly ILogger<Validador_solicitud> _logger;
    private readonly CacheInvalidator _invalidator;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex HoraRegex = new(
        @"^(\d{1,2}):(\d{2})\s*(AM|PM)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Captura el pais (ES|PT) y el prefijo de letras del codigo WBS.
    // Ej: ES1-8BB31.01.02 => pais "ES", prefijo "BB"
    //     PT1-2NB45       => pais "PT", prefijo "NB"
    private static readonly Regex CodigoWbsRegex = new(
        @"(ES|PT)1-\d([A-Z]{2,4})\d", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Validador_solicitud(
        ReglaValidacionDAO reglaDAO,
        SubtipoValidoDAO subtipoDAO,
        ReglaCategoriaDAO reglaCategoriaDAO,
        EmpresaValidaDAO empresaDAO,
        ReglaComentarioDAO reglaComentarioDAO,
        PrefijoEmpresaDAO prefijoDAO,
        HttpClient httpClient,
        IMemoryCache cache,
        ILogger<Validador_solicitud> logger,
        CacheInvalidator invalidator)
    {
        _reglaDAO = reglaDAO;
        _subtipoDAO = subtipoDAO;
        _reglaCategoriaDAO = reglaCategoriaDAO;
        _empresaDAO = empresaDAO;
        _reglaComentarioDAO = reglaComentarioDAO;
        _prefijoDAO = prefijoDAO;
        _httpClient = httpClient;
        _cache = cache;
        _logger = logger;
        _invalidator = invalidator;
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
            return await _reglaDAO.ObtenerReglasActivasAsync();
        }) ?? new List<ReglaValidacion>();

        var subtiposValidos = await _cache.GetOrCreateAsync("SubtiposActivos", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await _subtipoDAO.ObtenerSubtiposActivosAsync();
        }) ?? new HashSet<string>();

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

    private bool EvaluarRegla(ReglaValidacion regla, Solicitud s, HashSet<string> subtiposValidos)
    {
        try
        {
            return regla.TipoValidacion switch
            {


                //eliminar
                "OBLIGATORIO_ENTERO" => EvalObligatorioEntero(regla, s),

                //eliminar
                "OBLIGATORIO_TEXTO" => EvalObligatorioTexto(regla, s),

                //eliminar
                "OBLIGATORIO_FECHA" => EvalObligatorioFecha(regla, s),

                //eliminar"
                "FORMATO_EMAIL" => EvalFormatoEmail(regla, s),

                //eliminar
                "FORMATO_ENTERO_POSITIVO" => EvalEnteroPositivo(regla, s),

                // posible mejora en rango
                // Hay rango min
                "FORMATO_RANGO_MAX" => EvalRangoMax(regla, s),

                // Nuevos nombres alineados con main: parametrizables via Parametro1.
                "FORMATO_NUMERO_MENOR_QUE" => EvalNumeroMenorQue(regla, s),
                "FORMATO_NUMERO_MAYOR_QUE" => EvalNumeroMayorQue(regla, s),
                // Aliases legacy: redirigen al nuevo evaluador con limite implicito 0.
                // Mantenidos un release para que las reglas en BD sigan funcionando si
                // el script de migracion (MigrarTiposValidacion_NumeroFecha.sql) aun no
                // se ha ejecutado.
                "FORMATO_DECIMAL_NEGATIVO" => EvalNumeroMenorQue(regla, s),
                "FORMATO_DECIMAL_POSITIVO" => EvalNumeroMayorQue(regla, s),

                //Cambiar a campo contiene x (current request estatus contiene...)
                // Hacer el mensaje mas especifico
                "FORMATO_ESTADO_VALIDO" => EvalEstadoValido(regla, s),

                //eliminar
                // Solo digitos podria conservarse, este se eliminaria en caso de bloquear o filtrar de un modo u otro los tipos de valores numericos.
                "FORMATO_SOLO_DIGITOS" => EvalSoloDigitos(regla, s),

                // Existe una minima? si no , hacer un duplicado de longitud maxima, solo que la nueva sea un minimo, estas permitiendo un rango

                //Existe, esta mas abajo
                "FORMATO_LONGITUD_MAX" => EvalLongitudMax(regla, s),

                //Existe, esta mas abajo
                "FORMATO_FECHA_ANTERIOR_A_CAMPO" => EvalFechaAnteriorACampo(regla, s),

                // Nuevos nombres alineados con main: parametrizables via Parametro1.
                "FORMATO_FECHA_MENOR_QUE" => EvalFechaMenorQue(regla, s),
                "FORMATO_FECHA_MAYOR_QUE" => EvalFechaMayorQue(regla, s),
                // Alias legacy: FORMATO_FECHA_FUTURA == "fecha mayor que ahora".
                "FORMATO_FECHA_FUTURA" => EvalFechaMayorQue(regla, s),

                
                //Revisar funcionamiento actual de fecha futura, no se si añade dias a la fecha actual o a la fecha indicada en el campo
                "FORMATO_FECHA_FUTURA_DIAS" => EvalFechaFuturaDias(regla, s),

                // Ver como se comporta actualmente y revisar si es necesario cambiar a fecha entre dos campos
                "FORMATO_FECHA_MINIMA" => EvalFechaMinima(regla, s),

                //añadir fecha maxima//eliminar
                "FORMATO_REGEX" => EvalRegex(regla, s),

                //eliminar
                "FORMATO_CONTIENE_ESPACIO" => EvalContieneEspacio(regla, s),

                //Ver si esta es necesario o no
                // Se usaba originalmente pensado para horas, pero no se sabe si se puede aplicar a otros campos
                "FORMATO_MULTIPLO" => EvalMultiplo(regla, s),


                //eliminar
                //"SUBTIPO_VALIDO" => EvalSubtipoValido(regla, s, subtiposValidos),

                // Ver si se puede aclarar en el wizard sobre que valor debe igualar o si se puede cambiar a comparar campo (comparar que un campo tenga el mismo valor que otro campo)
                "FORMATO_VALOR_IGUAL" => EvalValorIgual(regla, s),

                // Ver como se comporta este evaluador
                "COMPARAR_CAMPO" => EvalCompararCampo(regla, s),

                // === Nuevos metodos de evaluacion (paquete completo) ===
                "FORMATO_RANGO_MIN" => EvalRangoMin(regla, s),
                "FORMATO_RANGO" => EvalRango(regla, s),
                "FORMATO_LONGITUD_MIN" => EvalLongitudMin(regla, s),
                "FORMATO_LONGITUD_EXACTA" => EvalLongitudExacta(regla, s),
                "FORMATO_PREFIJO" => EvalPrefijo(regla, s),
                "FORMATO_SUFIJO" => EvalSufijo(regla, s),
                "FORMATO_CONTIENE" => EvalContiene(regla, s),

                // El nombre FORMATO_NO_CONTIENE es un poco confuso porque la regla dispara si el valor CONTIENE el substring prohibido. Se podria cambiar a "FORMATO_CONTIENE_PROHIBIDO" o algo asi para mayor claridad.
                "FORMATO_NO_CONTIENE" => EvalNoContiene(regla, s),
                // Es esta necesaria? No es redundante con FORMATO_PREFIJO/SUFIJO/CONTIENE? Podria ser un comodin para casos puntuales que no encajen en las otras categorias de formato de texto.
                "FORMATO_MAYUSCULAS" => EvalMayusculas(regla, s),
                // Este tambien es un comodin para validar que el texto solo tenga letras y numeros, sin caracteres especiales ni espacios. Puede ser util para campos tipo codigo o identificador.
                "FORMATO_ALFANUMERICO" => EvalAlfanumerico(regla, s),
                // evaluador comodin para validar que un campo no tenga espacios en blanco (ni al inicio, ni al final, ni en medio). Puede ser util para campos tipo codigo o identificador donde no se permiten espacios.
                "FORMATO_SIN_ESPACIOS" => EvalSinEspacios(regla, s),
                // Ver que tanto beneficio ofrecen estas dos reglas de formato de fecha adicionales comparadas con las que ya existen (fecha anterior a campo, fecha futura, fecha minima). Podrian ser necesarias para cubrir casos puntuales de validacion de fechas que no encajen en las otras categorias, o podrian ser redundantes.
                "FORMATO_FECHA_MAXIMA" => EvalFechaMaxima(regla, s),
                "FORMATO_FECHA_PASADA" => EvalFechaPasada(regla, s),
                // Este evaluador es similar a COMPARAR_CAMPO pero especializado en comparar fechas y con la logica invertida (dispara si la fecha NO es posterior a la fecha de referencia). Podria ser util para validar que una fecha de inicio sea estrictamente anterior a una fecha de fin, o que una fecha de evento sea posterior a la fecha actual, etc.
                "FORMATO_FECHA_POSTERIOR_A_CAMPO" => EvalFechaPosteriorACampo(regla, s),
                "FORMATO_VALOR_DISTINTO" => EvalValorDistinto(regla, s),
                // Ver funcionamiento de no en lista. La idea es que el manager pueda configurar una lista de valores prohibidos para un campo determinado, y la regla dispare si el valor del campo esta en esa lista negra. Puede ser util para validar que un campo no tome ciertos valores no deseados, sin necesidad de crear una regla especifica para cada valor prohibido.
                "FORMATO_NO_EN_LISTA" => EvalNoEnLista(regla, s),
                //Aclarar este evaluador
                "COMPARAR_CAMPO_DISTINTO" => EvalCompararCampoDistinto(regla, s),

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

    private bool EvalObligatorioEntero(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is int intVal)
            return intVal == 0;
        return true; 
    }

    private bool EvalObligatorioTexto(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is string strVal)
            return string.IsNullOrWhiteSpace(strVal);
        return valor == null; 
    }

    private bool EvalObligatorioFecha(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is DateTime dt)
            return dt == default || dt == DateTime.MinValue;
        if (valor == null)
            return true; 
        return true; 
    }

    private bool EvalFormatoEmail(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; 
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

    /// <summary>
    /// Evaluador FORMATO_NUMERO_MENOR_QUE: dispara si el valor numerico NO es
    /// estrictamente menor que el limite indicado en Parametro1. Si Parametro1
    /// esta vacio el limite por defecto es 0 (alias del antiguo
    /// FORMATO_DECIMAL_NEGATIVO con limite implicito 0).
    /// </summary>
    private bool EvalNumeroMenorQue(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is not decimal decVal)
            return false;

        decimal limite = 0m;
        if (!string.IsNullOrWhiteSpace(regla.Parametro1)
            && !decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out limite))
        {
            return false;
        }

        // La regla DISPARA si el valor NO es menor que el limite.
        return decVal >= limite;
    }

    /// <summary>
    /// Evaluador FORMATO_NUMERO_MAYOR_QUE: dispara si el valor numerico NO es
    /// estrictamente mayor que el limite indicado en Parametro1. Si Parametro1
    /// esta vacio el limite por defecto es 0 (alias del antiguo
    /// FORMATO_DECIMAL_POSITIVO con limite implicito 0).
    /// </summary>
    private bool EvalNumeroMayorQue(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is not decimal decVal)
            return false;

        decimal limite = 0m;
        if (!string.IsNullOrWhiteSpace(regla.Parametro1)
            && !decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out limite))
        {
            return false;
        }

        // Caso especial para detalles.AmountInHours: si el subtipo no requiere
        // HoraInicio (p. ej. ON_CALL / AUSENCIA), AmountInHours = 0 es el valor
        // valido y la regla no debe disparar. Usamos HoraInicio == TimeSpan.Zero
        // como senal de "no se ha indicado hora", consistente con la regla de
        // categoria HORA_INICIO_NO_REQUERIDA. Solo aplica cuando el limite es 0
        // (preservamos el comportamiento original del antiguo DECIMAL_POSITIVO).
        if (limite == 0m
            && string.Equals(regla.CampoRuta, "detalles.AmountInHours", StringComparison.OrdinalIgnoreCase)
            && (s.detalles?.HoraInicio ?? TimeSpan.Zero) == TimeSpan.Zero)
        {
            return false;
        }

        // La regla DISPARA si el valor NO es mayor que el limite.
        return decVal <= limite;
    }

    private bool EvalEstadoValido(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor))
            return false; 

        if (string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;

        var valoresValidos = new HashSet<string>(
            regla.Parametro1.Split('|', StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);

        return !valoresValidos.Contains(valor.Trim());
    }

    private bool EvalValorIgual(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s) as string;
        if (string.IsNullOrWhiteSpace(valor) || string.IsNullOrWhiteSpace(regla.Parametro1))
            return false;
        return string.Equals(valor.Trim(), regla.Parametro1.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tipo generico parametrizable. Lee el valor del campo apuntado por
    /// CampoRuta y lo compara contra Parametro2 usando el operador en
    /// Parametro1 (IGUAL, DISTINTO, MAYOR, MENOR, MAYOR_IGUAL, MENOR_IGUAL,
    /// EN_LISTA, EMPIEZA_CON, CONTIENE). La regla DISPARA si la condicion se
    /// cumple (es decir, el manager describe el caso de error).
    /// Si CampoRuta no existe o el operador no se reconoce, retorna false
    /// (regla silenciosamente desactivada). El catch del evaluador padre
    /// loggea cualquier excepcion subyacente.
    /// </summary>
    private bool EvalCompararCampo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        var operador = (regla.Parametro1 ?? string.Empty).Trim().ToUpperInvariant();
        var valorComparar = regla.Parametro2 ?? string.Empty;

        if (string.IsNullOrEmpty(operador)) return false;

        var valorStr = valor?.ToString() ?? string.Empty;

        return operador switch
        {
            "IGUAL"        => CompararIgualdad(valor, valorComparar, esIgual: true),
            "DISTINTO"     => CompararIgualdad(valor, valorComparar, esIgual: false),
            "MAYOR"        => CompararNumerico(valor, valorComparar, (a, b) => a > b),
            "MENOR"        => CompararNumerico(valor, valorComparar, (a, b) => a < b),
            "MAYOR_IGUAL"  => CompararNumerico(valor, valorComparar, (a, b) => a >= b),
            "MENOR_IGUAL"  => CompararNumerico(valor, valorComparar, (a, b) => a <= b),
            "EN_LISTA"     => valorComparar
                .Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Any(v => string.Equals(v.Trim(), valorStr, StringComparison.OrdinalIgnoreCase)),
            "EMPIEZA_CON"  => valorStr.StartsWith(valorComparar, StringComparison.OrdinalIgnoreCase),
            "CONTIENE"     => valorStr.Contains(valorComparar, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static bool CompararIgualdad(object? valor, string valorComparar, bool esIgual)
    {
        if (valor == null)
            return esIgual ? string.IsNullOrEmpty(valorComparar) : !string.IsNullOrEmpty(valorComparar);

        var izquierdo = valor.ToString() ?? string.Empty;
        var iguales = string.Equals(izquierdo, valorComparar, StringComparison.OrdinalIgnoreCase);
        return esIgual ? iguales : !iguales;
    }

    private static bool CompararNumerico(object? valor, string valorComparar, Func<decimal, decimal, bool> op)
    {
        if (valor == null) return false;

        // Caso especial: comparar fechas como numero usando Ticks. Permite
        // expresar reglas tipo "FechaInicio > 2026-01-01".
        if (valor is DateTime dt)
        {
            if (!DateTime.TryParse(valorComparar, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaB))
                return false;
            return op(dt.Ticks, fechaB.Ticks);
        }

        if (!IntentarConvertirADecimal(valor, out var a)) return false;
        if (!decimal.TryParse(valorComparar, NumberStyles.Any, CultureInfo.InvariantCulture, out var b)) return false;
        return op(a, b);
    }

    private static bool IntentarConvertirADecimal(object valor, out decimal resultado)
    {
        switch (valor)
        {
            case decimal d: resultado = d; return true;
            case int i: resultado = i; return true;
            case long l: resultado = l; return true;
            case double dbl: resultado = (decimal)dbl; return true;
            case float f: resultado = (decimal)f; return true;
            case string str:
                return decimal.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out resultado);
            default:
                resultado = 0;
                return false;
        }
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
        var valorFecha = ObtenerFecha(regla.CampoRuta, s);
        var valorRef = ObtenerFecha(regla.Parametro1!, s);

        if (valorFecha == null || valorRef == null)
            return false;
        if (valorFecha.Value == DateTime.MinValue || valorRef.Value == DateTime.MinValue)
            return false;

        return valorFecha.Value < valorRef.Value;
    }

    /// <summary>
    /// Evaluador FORMATO_FECHA_MENOR_QUE: dispara si la fecha NO es
    /// estrictamente menor que la fecha de referencia en Parametro1 (ISO
    /// 8601, p.ej. "2026-12-31"). Si Parametro1 esta vacio se toma
    /// DateTime.Now como referencia.
    /// </summary>
    private bool EvalFechaMenorQue(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;

        DateTime referencia = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(regla.Parametro1)
            && !DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture, DateTimeStyles.None, out referencia))
        {
            return false;
        }

        // La regla DISPARA si la fecha NO es menor que la referencia.
        return fecha.Value >= referencia;
    }

    /// <summary>
    /// Evaluador FORMATO_FECHA_MAYOR_QUE: simetrico a FORMATO_FECHA_MENOR_QUE.
    /// Dispara si la fecha NO es estrictamente mayor que la fecha de
    /// referencia en Parametro1 (ISO 8601). Si Parametro1 esta vacio se toma
    /// DateTime.Now como referencia. Equivale al antiguo
    /// FORMATO_FECHA_FUTURA cuando Parametro1 esta vacio.
    /// </summary>
    private bool EvalFechaMayorQue(ReglaValidacion regla, Solicitud s)
    {
        var fecha = ObtenerFecha(regla.CampoRuta, s);
        if (fecha == null || fecha.Value == DateTime.MinValue)
            return false;

        DateTime referencia = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(regla.Parametro1)
            && !DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture, DateTimeStyles.None, out referencia))
        {
            return false;
        }

        // La regla DISPARA si la fecha NO es mayor que la referencia.
        return fecha.Value <= referencia;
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
            return false;
        return !subtiposValidos.Contains(valor.Trim());
    }

    // =========================================================================
    // NUEVOS METODOS DE EVALUACION (paquete completo) - Lira_pruebas
    // Cada Eval* devuelve true si la regla DISPARA (es decir, hay error).
    // =========================================================================

    // --- Numerico: complementos de RANGO_MAX ---
    private bool EvalRangoMin(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor == null) return false;
        if (!decimal.TryParse(valor.ToString(), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var num)) return false;
        if (!decimal.TryParse(regla.Parametro1, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var min)) return false;
        return num < min;
    }

    private bool EvalRango(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor == null) return false;
        if (!decimal.TryParse(valor.ToString(), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var num)) return false;
        if (!decimal.TryParse(regla.Parametro1, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var min)) return false;
        if (!decimal.TryParse(regla.Parametro2, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var max)) return false;
        return num < min || num > max;
    }

    // --- Texto: longitud min / exacta ---
    private bool EvalLongitudMin(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
        if (!int.TryParse(regla.Parametro1, out var min)) return false;
        return valor.Length < min;
    }

    private bool EvalLongitudExacta(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
        if (!int.TryParse(regla.Parametro1, out var len)) return false;
        return valor.Length != len;
    }

    // --- Texto: prefijo / sufijo / contiene / no contiene ---
    private bool EvalPrefijo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        var prefijo = regla.Parametro1;
        if (string.IsNullOrEmpty(valor) || string.IsNullOrEmpty(prefijo)) return false;
        return !valor.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalSufijo(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        var sufijo = regla.Parametro1;
        if (string.IsNullOrEmpty(valor) || string.IsNullOrEmpty(sufijo)) return false;
        return !valor.EndsWith(sufijo, StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalContiene(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        var sub = regla.Parametro1;
        if (string.IsNullOrEmpty(valor) || string.IsNullOrEmpty(sub)) return false;
        return !valor.Contains(sub, StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalNoContiene(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        var sub = regla.Parametro1;
        if (string.IsNullOrEmpty(valor) || string.IsNullOrEmpty(sub)) return false;
        return valor.Contains(sub, StringComparison.OrdinalIgnoreCase);
    }

    // --- Texto: forma del contenido ---
    private bool EvalMayusculas(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        if (string.IsNullOrEmpty(valor)) return false;
        // Dispara si alguna letra esta en minuscula
        return valor.Any(c => char.IsLetter(c) && !char.IsUpper(c));
    }

    private bool EvalAlfanumerico(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        if (string.IsNullOrEmpty(valor)) return false;
        return valor.Any(c => !char.IsLetterOrDigit(c));
    }

    private bool EvalSinEspacios(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString();
        if (string.IsNullOrEmpty(valor)) return false;
        return valor.Any(char.IsWhiteSpace);
    }

    // --- Fechas: complementos ---
    private bool EvalFechaMaxima(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is not DateTime fecha) return false;
        if (!DateTime.TryParse(regla.Parametro1, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var topeMax)) return false;
        return fecha.Date > topeMax.Date;
    }

    private bool EvalFechaPasada(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s);
        if (valor is not DateTime fecha) return false;
        // Dispara si la fecha es hoy o futura (no es estrictamente pasada)
        return fecha.Date >= DateTime.Today;
    }

    private bool EvalFechaPosteriorACampo(ReglaValidacion regla, Solicitud s)
    {
        var valorThis = ObtenerValor(regla.CampoRuta, s);
        var valorRef = ObtenerValor(regla.Parametro1 ?? string.Empty, s);
        if (valorThis is not DateTime f1 || valorRef is not DateTime f2) return false;
        // Dispara si esta fecha NO es estrictamente posterior a la referencia
        return f1 <= f2;
    }

    // --- Comparaciones: complementos ---
    private bool EvalValorDistinto(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
        var prohibido = regla.Parametro1 ?? string.Empty;
        return string.Equals(valor.Trim(), prohibido.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private bool EvalNoEnLista(ReglaValidacion regla, Solicitud s)
    {
        var valor = ObtenerValor(regla.CampoRuta, s)?.ToString()?.Trim() ?? string.Empty;
        var listaNegra = (regla.Parametro1 ?? string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim());
        return listaNegra.Any(v => string.Equals(v, valor, StringComparison.OrdinalIgnoreCase));
    }

    private bool EvalCompararCampoDistinto(ReglaValidacion regla, Solicitud s)
    {
        var v1 = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
        var v2 = ObtenerValor(regla.Parametro1 ?? string.Empty, s)?.ToString() ?? string.Empty;
        // Dispara si los dos valores SON iguales (la regla pide que sean distintos)
        return string.Equals(v1.Trim(), v2.Trim(), StringComparison.OrdinalIgnoreCase);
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
            "RequestSubtype" => s.SubtipoObj.Codigo ,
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
                //Finalizada la revision de evaluadores de reglas generales , se revisaran mas estas

                //TODO: Revisar estas reglas despues de revisar reglas generales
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

                // === Nuevos metodos por categoria (paquete completo) ===
                "AMOUNT_MIN_HORAS" => EvalCatAmountMinHoras(regla, s),
                "AMOUNT_RANGO_HORAS" => EvalCatAmountRangoHoras(regla, s),
                "FECHA_NO_FIN_SEMANA" => EvalCatFechaNoFinSemana(s),
                "REQUIERE_COMENTARIO" => EvalCatRequiereComentario(s),
                "REQUIERE_COMENTARIO_LONGITUD" => EvalCatRequiereComentarioLongitud(regla, s),
                "HORA_FIN_OBLIGATORIA" => EvalCatHoraFinObligatoria(s),

                _ => false
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Fallo evaluando regla de categoria {Codigo} ({Tipo}) para solicitud {IdSolicitud}",
                regla.Codigo, regla.TipoValidacion, s.IdSolicitud);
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

    // =========================================================================
    // NUEVOS METODOS DE EVALUACION POR CATEGORIA - Lira_pruebas
    // =========================================================================

    private bool EvalCatAmountMinHoras(ReglaCategoria regla, Solicitud s)
    {
        var horas = s.detalles?.AmountInHours;
        if (horas == null) return false;
        if (!decimal.TryParse(regla.Parametro1, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var min)) return false;
        return horas.Value < min;
    }

    private bool EvalCatAmountRangoHoras(ReglaCategoria regla, Solicitud s)
    {
        var horas = s.detalles?.AmountInHours;
        if (horas == null) return false;
        if (!decimal.TryParse(regla.Parametro1, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var min)) return false;
        if (!decimal.TryParse(regla.Parametro2, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var max)) return false;
        return horas.Value < min || horas.Value > max;
    }

    private bool EvalCatFechaNoFinSemana(Solicitud s)
    {
        if (s.detalles?.FechaInicio == null) return false;
        var dia = s.detalles.FechaInicio.Value.DayOfWeek;
        return dia == DayOfWeek.Saturday || dia == DayOfWeek.Sunday;
    }

    private bool EvalCatRequiereComentario(Solicitud s)
    {
        var comentario = s.detalles?.CommentsNotes;
        return string.IsNullOrWhiteSpace(comentario);
    }

    private bool EvalCatRequiereComentarioLongitud(ReglaCategoria regla, Solicitud s)
    {
        var comentario = s.detalles?.CommentsNotes ?? string.Empty;
        if (!int.TryParse(regla.Parametro1, out var min)) return false;
        return comentario.Trim().Length < min;
    }

    private bool EvalCatHoraFinObligatoria(Solicitud s)
    {
        // Hora de fin se infiere de HoraInicio + AmountInHours; consideramos
        // que "tiene hora fin" cuando ambos campos estan presentes.
        var horaInicio = s.detalles?.HoraInicio;
        var horas = s.detalles?.AmountInHours;
        return horaInicio == null || horas == null || horas.Value <= 0;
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

    /// <summary>
    /// Valida el campo CommentsNotes aplicando las reglas almacenadas en la tabla
    /// ReglasComentario. La logica del motor sigue siendo conditional (CMT-002..004
    /// dependen del resultado de CMT-001/CMT-002), pero los codigos, mensajes,
    /// severidades y prefijos de codigo se externalizan a la BD.
    /// </summary>
    public async Task<Dictionary<int, List<ValidationError>>> ValidarComentariosLoteAsync(List<Solicitud> solicitudes)
    {
        var resultados = new Dictionary<int, List<ValidationError>>();
        var listaComentarios = new List<string>();

        // 1. Extraemos los comentarios manteniendo el orden exacto de las solicitudes
        foreach (var s in solicitudes)
        {
            resultados[s.IdSolicitud] = new List<ValidationError>();
            listaComentarios.Add(s.detalles?.CommentsNotes ?? string.Empty);
        }

        // 2. LLAMADA HTTP MASIVA A LA API DE PYTHON con 1 reintento en caso de
        //    cold-start del Azure App Service (suele tardar mas la 1a llamada
        //    tras inactividad). Si tras los 2 intentos sigue fallando, dejamos
        //    el log y devolvemos el diccionario vacio (mismo comportamiento
        //    que antes, pero ahora visible en consola).
        var requestPayload = new { comentarios = listaComentarios };
        const int maxIntentos = 2;
        for (int intento = 1; intento <= maxIntentos; intento++)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("/validar-comentarios-lote", requestPayload);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "API comentarios devolvio {StatusCode} en intento {Intento}/{Max} (lote de {N} solicitudes)",
                        (int)response.StatusCode, intento, maxIntentos, solicitudes.Count);

                    if (intento < maxIntentos) continue;
                    break;
                }

                // Recibimos una lista de listas de errores (ej: [[error1], [], [error2, error3]])
                var erroresIA = await response.Content.ReadFromJsonAsync<List<List<ValidationError>>>();

                if (erroresIA == null)
                {
                    _logger.LogWarning(
                        "API comentarios devolvio JSON nulo/vacio (lote de {N} solicitudes)",
                        solicitudes.Count);
                    break;
                }

                if (erroresIA.Count != solicitudes.Count)
                {
                    _logger.LogWarning(
                        "API comentarios devolvio {DevueltosN} listas pero se esperaban {EsperadosN}; se descartan",
                        erroresIA.Count, solicitudes.Count);
                    break;
                }

                // Asignamos los errores devueltos a la solicitud correspondiente
                for (int i = 0; i < solicitudes.Count; i++)
                {
                    var idSolicitud = solicitudes[i].IdSolicitud;
                    if (erroresIA[i] != null && erroresIA[i].Any())
                    {
                        resultados[idSolicitud].AddRange(erroresIA[i]);
                    }
                }
                break; // exito, salimos del bucle de reintentos
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogWarning(ex,
                    "Timeout llamando a la API de comentarios en intento {Intento}/{Max} (lote de {N} solicitudes)",
                    intento, maxIntentos, solicitudes.Count);
                if (intento >= maxIntentos) break;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex,
                    "Error de red llamando a la API de comentarios en intento {Intento}/{Max} (lote de {N} solicitudes)",
                    intento, maxIntentos, solicitudes.Count);
                if (intento >= maxIntentos) break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error inesperado llamando a la API de comentarios (lote de {N} solicitudes)",
                    solicitudes.Count);
                break; // sin reintento ante errores no transitorios
            }
        }

        // 3. CROSS-CHECK: empresa por codigo (deterministico) vs empresa por IA
        //    Aqui se materializan las reglas CMT-005 (prefijo nuevo) y
        //    CMT-006 (discrepancia IA vs codigo).
        await AplicarCrossCheckEmpresaAsync(solicitudes, listaComentarios, resultados);

        return resultados;
    }

    /// <summary>
    /// Extrae TODOS los codigos WBS del comentario y los resuelve contra
    /// PrefijosEmpresa usando (Prefijo, Pais) como clave. Devuelve un resultado
    /// por cada codigo detectado, en orden de aparicion y sin deduplicar. Si el
    /// par no esta registrado, Empresa viene a null y el llamador puede emitir
    /// CMT-005. Lista vacia si el comentario no contiene codigo alguno.
    /// </summary>
    public async Task<List<(string Prefijo, string Pais, string? Empresa)>> ResolverEmpresasPorCodigoAsync(string? comentario)
    {
        var resultados = new List<(string, string, string?)>();
        if (string.IsNullOrWhiteSpace(comentario))
            return resultados;

        var matches = CodigoWbsRegex.Matches(comentario);
        if (matches.Count == 0)
            return resultados;

        var mapa = await _prefijoDAO.ObtenerMapaAsync();
        foreach (Match match in matches)
        {
            var pais = match.Groups[1].Value.ToUpperInvariant();
            var prefijo = match.Groups[2].Value.ToUpperInvariant();
            resultados.Add(mapa.TryGetValue((prefijo, pais), out var empresa)
                ? (prefijo, pais, empresa)
                : (prefijo, pais, null));
        }
        return resultados;
    }

    /// <summary>
    /// Variante de compatibilidad que devuelve solo el primer codigo resuelto.
    /// Conservada para no romper firmas externas si existieran.
    /// </summary>
    public async Task<(string? Prefijo, string? Empresa)> ResolverEmpresaPorCodigoAsync(string? comentario)
    {
        var todos = await ResolverEmpresasPorCodigoAsync(comentario);
        return todos.Count == 0 ? (null, null) : (todos[0].Prefijo, todos[0].Empresa);
    }

    // Valores que la IA (o nuestro fallback) devuelve cuando no detecta empresa.
    // Centralizado aqui para no comparar contra literales dispersos por el codigo.
    private static readonly HashSet<string> EmpresaSinDetectarValores = new(StringComparer.OrdinalIgnoreCase)
    {
        "Sin detectar",
        "No detectado",
        "Desconocido",
        "Unknown",
        "N/A",
        "NA"
    };

    private static bool EsEmpresaDetectada(string? valor) =>
        !string.IsNullOrWhiteSpace(valor) && !EmpresaSinDetectarValores.Contains(valor.Trim());

    // Normaliza un nombre de empresa para compararlo de forma tolerante: minuscula
    // invariante, sin acentos, sin sufijos societarios (S.A., S.L., Lda., Inc.) y
    // colapsando cualquier no-letra/no-digito a un solo espacio. Asi "Telefonica",
    // "Telefónica" y "TELEFONICA S.A." quedan como "telefonica".
    private static readonly Regex SufijosSocietariosRegex = new(
        @"\b(s\.?a\.?u?\.?|s\.?l\.?u?\.?|lda\.?|inc\.?|ltd\.?|gmbh)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex NoAlfanumericoRegex = new(
        @"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    private static string NormalizarNombreEmpresa(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return string.Empty;

        var sinAcentos = new string(
            valor.Normalize(NormalizationForm.FormD)
                 .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                 .ToArray()
        );

        var sinSufijos = SufijosSocietariosRegex.Replace(sinAcentos.ToLowerInvariant(), " ");
        return NoAlfanumericoRegex.Replace(sinSufijos, " ").Trim();
    }

    /// <summary>
    /// Aplica las reglas de cross-check (CMT-005, CMT-006) al lote. Llama a la
    /// IA para detectar empresas y compara con la empresa resuelta por codigo.
    /// Los errores se agregan en place al diccionario de resultados.
    /// Las reglas respetan el flag Activa de ReglasComentario, por lo que se
    /// pueden desactivar desde la vista de administracion.
    /// </summary>
    private async Task AplicarCrossCheckEmpresaAsync(
        List<Solicitud> solicitudes,
        List<string> comentarios,
        Dictionary<int, List<ValidationError>> resultados)
    {
        // Cargar reglas activas CMT-005/CMT-006 desde ReglasComentarioTemp.
        // Esta tabla es un duplicado temporal que contiene tambien las reglas
        // clasicas; usar la copia evita que la API Python vea los nuevos
        // TipoValidacion en la tabla original.
        var reglasComentario = await _cache.GetOrCreateAsync("ReglasComentarioTempActivas", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await _reglaComentarioDAO.ObtenerTodasDesdeTempAsync();
        }) ?? new List<ReglaComentario>();

        var reglaPrefijoNuevo = reglasComentario.FirstOrDefault(
            r => r.Activa && r.TipoValidacion == "COMMENT_PREFIJO_NUEVO");
        var reglaCrossCheck = reglasComentario.FirstOrDefault(
            r => r.Activa && r.TipoValidacion == "COMMENT_CROSSCHECK_EMPRESA");
        var reglaMultiEmpresa = reglasComentario.FirstOrDefault(
            r => r.Activa && r.TipoValidacion == "COMMENT_CODIGOS_MULTIEMPRESA");
        var reglaEmpresaInferida = reglasComentario.FirstOrDefault(
            r => r.Activa && r.TipoValidacion == "COMMENT_EMPRESA_INFERIDA_POR_CODIGO");

        // Si las cuatro reglas estan desactivadas no hace falta llamar a la IA
        if (reglaPrefijoNuevo == null && reglaCrossCheck == null
            && reglaMultiEmpresa == null && reglaEmpresaInferida == null)
            return;

        // Deteccion via IA (lote). Si falla, devuelve "Sin detectar" por fila.
        List<string> empresasIA;
        try
        {
            empresasIA = await _empresaDAO.ObtenerEmpresasEnLoteAsync(comentarios);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Deteccion de empresa por IA fallo para lote de {N} comentarios; cross-check usara solo codigo WBS",
                comentarios.Count);
            empresasIA = comentarios.Select(_ => "Sin detectar").ToList();
        }

        for (int i = 0; i < solicitudes.Count; i++)
        {
            var idSolicitud = solicitudes[i].IdSolicitud;
            var matches = await ResolverEmpresasPorCodigoAsync(comentarios[i]);
            var empresaIA = i < empresasIA.Count ? empresasIA[i] : null;

            // Empresas unicas (normalizadas) resueltas por codigo en este comentario.
            // Usamos normalizacion para que "BBVA" y "BBVA S.A." no cuenten como dos.
            var empresasResueltasNorm = matches
                .Where(m => !string.IsNullOrWhiteSpace(m.Empresa))
                .Select(m => NormalizarNombreEmpresa(m.Empresa))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            // Supresion de CMT-003: si al menos un codigo resolvio una empresa,
            // la empresa ya se conoce aunque el nombre no aparezca literal.
            if (empresasResueltasNorm.Count > 0)
            {
                resultados[idSolicitud].RemoveAll(e => e.Codigo == "CMT-003");
            }

            // CMT-008: la empresa la sabemos por el codigo pero el nombre no
            // esta escrito explicitamente en el texto. Reemplaza el silencio
            // total que dejaba la supresion de CMT-003: deja rastro (WARNING)
            // para que se pueda auditar "comentarios informales".
            if (reglaEmpresaInferida != null && empresasResueltasNorm.Count > 0)
            {
                var textoNorm = NormalizarNombreEmpresa(comentarios[i]);
                // Empresas (nombre original) resueltas por codigo cuyo nombre
                // normalizado no aparece como substring del texto normalizado.
                var inferidas = matches
                    .Where(m => !string.IsNullOrWhiteSpace(m.Empresa))
                    .Select(m => m.Empresa!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(emp =>
                    {
                        var empNorm = NormalizarNombreEmpresa(emp);
                        return !string.IsNullOrWhiteSpace(empNorm)
                               && !textoNorm.Contains(empNorm);
                    })
                    .ToList();

                if (inferidas.Count > 0)
                {
                    var listado = string.Join(", ", inferidas);
                    resultados[idSolicitud].Add(new ValidationError
                    {
                        Codigo = reglaEmpresaInferida.Codigo,
                        Campo = reglaEmpresaInferida.Campo,
                        Tabla = reglaEmpresaInferida.Tabla,
                        Severidad = reglaEmpresaInferida.Severidad,
                        Descripcion = $"{reglaEmpresaInferida.Descripcion} ({listado})"
                    });
                }
            }

            // CMT-005: emitir uno por cada (Prefijo, Pais) detectado que no este
            // registrado. Un mismo prefijo en distinto pais cuenta como caso distinto.
            if (reglaPrefijoNuevo != null)
            {
                var paresNoRegistrados = matches
                    .Where(m => m.Empresa == null)
                    .Select(m => (m.Prefijo, m.Pais))
                    .Distinct()
                    .ToList();

                foreach (var (prefijo, pais) in paresNoRegistrados)
                {
                    resultados[idSolicitud].Add(new ValidationError
                    {
                        Codigo = reglaPrefijoNuevo.Codigo,
                        Campo = reglaPrefijoNuevo.Campo,
                        Tabla = reglaPrefijoNuevo.Tabla,
                        Severidad = reglaPrefijoNuevo.Severidad,
                        Descripcion = $"{reglaPrefijoNuevo.Descripcion} (pais: '{pais}', prefijo: '{prefijo}')"
                    });
                }
            }

            // CMT-007: el comentario menciona codigos de empresas distintas entre si
            // (ej. "trabaje en ES1-8BB... y ES1-7CX..."). Se emite aunque la IA falle.
            if (reglaMultiEmpresa != null && empresasResueltasNorm.Count > 1)
            {
                var listado = string.Join(", ",
                    matches.Where(m => !string.IsNullOrWhiteSpace(m.Empresa))
                           .Select(m => m.Empresa)
                           .Distinct(StringComparer.OrdinalIgnoreCase));
                resultados[idSolicitud].Add(new ValidationError
                {
                    Codigo = reglaMultiEmpresa.Codigo,
                    Campo = reglaMultiEmpresa.Campo,
                    Tabla = reglaMultiEmpresa.Tabla,
                    Severidad = reglaMultiEmpresa.Severidad,
                    Descripcion = $"{reglaMultiEmpresa.Descripcion} (empresas detectadas: {listado})"
                });
            }

            // CMT-006: discrepancia entre codigo e IA. Solo aplica cuando el
            // comentario resuelve a UNA empresa (para no solapar con CMT-007)
            // y la IA devuelve otra distinta tras normalizar.
            if (reglaCrossCheck != null
                && empresasResueltasNorm.Count == 1
                && EsEmpresaDetectada(empresaIA)
                && !empresasResueltasNorm[0].Equals(NormalizarNombreEmpresa(empresaIA), StringComparison.Ordinal))
            {
                var empresaCodigoDisplay = matches.First(m => !string.IsNullOrWhiteSpace(m.Empresa)).Empresa;
                resultados[idSolicitud].Add(new ValidationError
                {
                    Codigo = reglaCrossCheck.Codigo,
                    Campo = reglaCrossCheck.Campo,
                    Tabla = reglaCrossCheck.Tabla,
                    Severidad = reglaCrossCheck.Severidad,
                    Descripcion = $"{reglaCrossCheck.Descripcion} (codigo: '{empresaCodigoDisplay}', IA: '{empresaIA}')"
                });
            }
        }
    }
    /// <summary>
    /// Valida un único comentario directamente contra el endpoint original.
    /// Ideal para usar en la vista de Edición (Edit) donde solo hay 1 solicitud.
    /// </summary>
    public async Task<List<ValidationError>> ValidarComentarioIndividualAsync(Solicitud s)
    {
        var textoComentario = s.detalles?.CommentsNotes ?? string.Empty;

        var cacheKey = "CmtApi_" + textoComentario.GetHashCode().ToString("X");
        var cached = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            // Asociamos el token compartido para que cualquier write a
            // ReglasComentario evicte de golpe TODAS las entradas CmtApi
            // mediante CacheInvalidator.InvalidateCmtApi.
            entry.AddExpirationToken(_invalidator.CmtApiToken);
            try
            {
                var response = await _httpClient.PostAsJsonAsync("/validar-comentario", new { texto = textoComentario });
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<ValidationError>>() ?? new List<ValidationError>();
                }
                _logger.LogWarning(
                    "API comentarios devolvio {StatusCode} validando solicitud {IdSolicitud}",
                    (int)response.StatusCode, s.IdSolicitud);
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogWarning(ex,
                    "Timeout llamando a la API de comentarios para solicitud {IdSolicitud}",
                    s.IdSolicitud);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex,
                    "Error de red llamando a la API de comentarios para solicitud {IdSolicitud}",
                    s.IdSolicitud);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error inesperado llamando a la API de comentarios para solicitud {IdSolicitud}",
                    s.IdSolicitud);
            }
            return new List<ValidationError>();
        });

        return cached ?? new List<ValidationError>();
    }
}
