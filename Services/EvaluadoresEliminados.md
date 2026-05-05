# Evaluadores eliminados de Lira_pruebas

Este documento conserva la implementación original de los evaluadores que se
removieron del switch del `Validador_solicitud.cs` para alinear Lira_pruebas con
main lo más posible. Si en el futuro se necesita reactivar alguno, copiar el
método y volver a registrarlo en el switch + en `TipoReglaMetadata.Generales`.

---

## Resumen de cambios

| Fecha | Acción | Tipos afectados |
|---|---|---|
| Paso B (commit `78ea6ed`) | eliminados | `OBLIGATORIO_*`, `FORMATO_EMAIL`, `FORMATO_ENTERO_POSITIVO`, `FORMATO_ESTADO_VALIDO`, `FORMATO_REGEX`, `FORMATO_CONTIENE_ESPACIO`, `SUBTIPO_VALIDO`, `FORMATO_PREFIJO`, `FORMATO_SUFIJO`, `FORMATO_NO_CONTIENE`, `FORMATO_MAYUSCULAS`, `FORMATO_ALFANUMERICO`, `FORMATO_SIN_ESPACIOS`, `FORMATO_VALOR_DISTINTO`, `FORMATO_NO_EN_LISTA` |
| Reduccion 19→17 (commit `1d93d4c`) | eliminados | `FORMATO_RANGO`, `FORMATO_LONGITUD_EXACTA`, `COMPARAR_CAMPO_DISTINTO` |
| Reduccion 19→17 (commit `1d93d4c`) | renombrados | `FORMATO_LONGITUD_MIN` → `FORMATO_LONGITUD_MINIMA`, `FORMATO_CONTIENE` → `FORMATO_CAMPO_CONTIENE` (alinear con main) |
| Reduccion 17→15 (commit `f088e13`) | eliminados | `FORMATO_FECHA_PASADA`, `FORMATO_FECHA_FUTURA_DIAS` |
| Reduccion 15→11 (commit `0a3f5f9`) | eliminados | `FORMATO_RANGO_MAX`, `FORMATO_RANGO_MIN`, `FORMATO_FECHA_MINIMA`, `FORMATO_FECHA_MAXIMA` (par redundante con `NUMERO_MENOR_QUE`/`NUMERO_MAYOR_QUE`/`FECHA_MENOR_QUE`/`FECHA_MAYOR_QUE`) |
| General — eliminado temporal | eliminado | `COMPARAR_CAMPO` (recuperable; ver implementacion abajo) |
| Categoria — limpieza extras | eliminados | `AMOUNT_RANGO_HORAS`, `FECHA_NO_FIN_SEMANA`, `REQUIERE_COMENTARIO`, `REQUIERE_COMENTARIO_LONGITUD`, `HORA_FIN_OBLIGATORIA` (se conserva `AMOUNT_MIN_HORAS`) |

Tras estos cambios el catálogo general queda con **13 evaluadores**: 11 alineados
con main + 2 extras propios de Lira_pruebas (`FORMATO_FECHA_POSTERIOR_A_CAMPO`,
`COMPARAR_CAMPO`).

> Las reglas existentes en BD que usaban los 4 tipos eliminados se migran
> automaticamente con `SQL/MigrarRangoYFechaMinMax.sql`. El script ajusta el
> Parametro1 (+1/-1 para numeros, +/- 1 dia para fechas) para preservar el
> predicado disparador exacto. Para campos decimales hay drift de 1 unidad
> que puede requerir revision manual (ver el aviso del script).

---

## Implementación original (para reactivar si se necesita)

### `FORMATO_RANGO`

Disparaba si el valor numérico estaba **fuera** del rango `[Param1, Param2]`.

```csharp
private bool EvalRango(ReglaValidacion regla, Solicitud s)
{
    var valor = ObtenerValor(regla.CampoRuta, s);
    if (valor == null) return false;
    if (!decimal.TryParse(valor.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var num)) return false;
    if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out var min)) return false;
    if (!decimal.TryParse(regla.Parametro2, NumberStyles.Any, CultureInfo.InvariantCulture, out var max)) return false;
    return num < min || num > max;
}
```

**Reemplazo**: combinar `FORMATO_RANGO_MIN` (Param1=min) y `FORMATO_RANGO_MAX`
(Param1=max) como dos reglas separadas.

### `FORMATO_LONGITUD_EXACTA`

Disparaba si la longitud del texto era distinta de Param1.

```csharp
private bool EvalLongitudExacta(ReglaValidacion regla, Solicitud s)
{
    var valor = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
    if (!int.TryParse(regla.Parametro1, out var len)) return false;
    return valor.Length != len;
}
```

**Reemplazo**: `FORMATO_LONGITUD_MAX` y `FORMATO_LONGITUD_MINIMA` con el mismo
valor.

### `COMPARAR_CAMPO_DISTINTO`

Disparaba si dos campos tenían el mismo valor (la regla pedía que fueran
distintos). Param1 era el `CampoRuta` del campo de referencia.

```csharp
private bool EvalCompararCampoDistinto(ReglaValidacion regla, Solicitud s)
{
    var v1 = ObtenerValor(regla.CampoRuta, s)?.ToString() ?? string.Empty;
    var v2 = ObtenerValor(regla.Parametro1 ?? string.Empty, s)?.ToString() ?? string.Empty;
    return string.Equals(v1.Trim(), v2.Trim(), StringComparison.OrdinalIgnoreCase);
}
```

### `FORMATO_FECHA_PASADA`

Disparaba si la fecha era hoy o futura (es decir, NO era estrictamente pasada).

```csharp
private bool EvalFechaPasada(ReglaValidacion regla, Solicitud s)
{
    var valor = ObtenerValor(regla.CampoRuta, s);
    if (valor is not DateTime fecha) return false;
    // Dispara si la fecha es hoy o futura (no es estrictamente pasada)
    return fecha.Date >= DateTime.Today;
}
```

**Reemplazo**: `COMPARAR_CAMPO` con operador `MENOR` y `Parametro2` = una fecha
cercana a hoy (no perfecto, requiere actualizar la regla cada cierto tiempo).
Alternativa más limpia si vuelve a hacer falta: reactivar el evaluador propio,
no es complicado.

### `FORMATO_FECHA_FUTURA_DIAS`

Disparaba si la fecha estaba a más de N días en el futuro.

```csharp
private bool EvalFechaFuturaDias(ReglaValidacion regla, Solicitud s)
{
    var fecha = ObtenerFecha(regla.CampoRuta, s);
    if (fecha == null || fecha.Value == DateTime.MinValue)
        return false;
    if (!int.TryParse(regla.Parametro1, out int dias))
        return false;
    return fecha.Value > DateTime.Now.AddDays(dias);
}
```

**Reemplazo**: no hay equivalente directo en COMPARAR_CAMPO porque Param2 no
admite expresiones dinámicas (`Now.AddDays(N)`). Si vuelve a hacer falta,
reactivar el evaluador propio.

**(Continuación de `COMPARAR_CAMPO_DISTINTO` arriba)**: `COMPARAR_CAMPO` con
operador `DISTINTO` (si Param2 puede ser un path a otro campo). En la
implementación actual del operador, Param2 se compara literalmente como string;
para comparar contra otro campo habría que extender el parseo de Param2 para
detectar paths.

### `FORMATO_RANGO_MAX`

Disparaba si el valor era estrictamente mayor que Param1 (excede el máximo).

```csharp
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
```

**Reemplazo**: `FORMATO_NUMERO_MENOR_QUE` con `Parametro1 = X+1` (para enteros).
Para decimales hay drift de 1 unidad — ver `SQL/MigrarRangoYFechaMinMax.sql`.

### `FORMATO_RANGO_MIN`

Disparaba si el valor era estrictamente menor que Param1 (por debajo del mínimo).

```csharp
private bool EvalRangoMin(ReglaValidacion regla, Solicitud s)
{
    var valor = ObtenerValor(regla.CampoRuta, s);
    if (valor == null) return false;
    if (!decimal.TryParse(valor.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var num)) return false;
    if (!decimal.TryParse(regla.Parametro1, NumberStyles.Any, CultureInfo.InvariantCulture, out var min)) return false;
    return num < min;
}
```

**Reemplazo**: `FORMATO_NUMERO_MAYOR_QUE` con `Parametro1 = X-1`.

### `FORMATO_FECHA_MINIMA`

Disparaba si la fecha era estrictamente anterior a Param1 (anterior al mínimo).

```csharp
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
```

**Reemplazo**: `FORMATO_FECHA_MAYOR_QUE` con `Parametro1 = X - 1 día`.

### `FORMATO_FECHA_MAXIMA`

Disparaba si la fecha era estrictamente posterior a Param1 (posterior al máximo).
A diferencia de los demás, comparaba sólo `.Date` (ignoraba la hora).

```csharp
private bool EvalFechaMaxima(ReglaValidacion regla, Solicitud s)
{
    var valor = ObtenerValor(regla.CampoRuta, s);
    if (valor is not DateTime fecha) return false;
    if (!DateTime.TryParse(regla.Parametro1, CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var topeMax)) return false;
    return fecha.Date > topeMax.Date;
}
```

**Reemplazo**: `FORMATO_FECHA_MENOR_QUE` con `Parametro1 = X + 1 día`. La
diferencia "Date vs Value completo" se vuelve irrelevante porque ahora la
referencia tiene `00:00:00`, así que comparar el día es equivalente a comparar
el `Value` completo cuando las fechas en BD también vienen sin hora.

### Evaluadores eliminados en Paso B

Los siguientes evaluadores se eliminaron en Paso B (commit `78ea6ed`). Para ver
la implementación original, consultar el commit padre `870f8fa`:

- `OBLIGATORIO_ENTERO`, `OBLIGATORIO_TEXTO`, `OBLIGATORIO_FECHA`
- `FORMATO_EMAIL`
- `FORMATO_ENTERO_POSITIVO`
- `FORMATO_ESTADO_VALIDO`
- `FORMATO_REGEX` ⚠️ marca: si vuelve a hacer falta, reimplementar con
  `Regex.IsMatch(valor.Trim(), regla.Parametro1)`. Marcado como
  `NivelSeguridadEdicion.Peligroso` por riesgo de ReDoS.
- `FORMATO_CONTIENE_ESPACIO`
- `SUBTIPO_VALIDO`
- `FORMATO_PREFIJO` (cubierto por `COMPARAR_CAMPO + EMPIEZA_CON`)
- `FORMATO_SUFIJO` (cubierto por `COMPARAR_CAMPO + TERMINA_CON`)
- `FORMATO_NO_CONTIENE`
- `FORMATO_MAYUSCULAS`, `FORMATO_ALFANUMERICO`, `FORMATO_SIN_ESPACIOS`
- `FORMATO_VALOR_DISTINTO` (cubierto por `COMPARAR_CAMPO + DISTINTO`)
- `FORMATO_NO_EN_LISTA` (cubierto por `COMPARAR_CAMPO + NO_EN_LISTA`)

### Aliases legacy retirados

En commit `2fb1ac3` se eliminaron también los aliases legacy del switch:

- `FORMATO_DECIMAL_NEGATIVO` (disparaba si valor < 0)
- `FORMATO_DECIMAL_POSITIVO` (disparaba si valor <= 0)
- `FORMATO_FECHA_FUTURA` (disparaba si fecha > Now)

Si quedan reglas en BD con esos tipos, ahora son zombies funcionales (caen al
`_ => false`). Para limpiarlas manualmente o migrarlas a equivalentes, ver
`SQL/MigrarTiposValidacion_NumeroFecha.sql` y `SQL/LimpiarTiposObsoletos.sql`.

---

## Implementación — `COMPARAR_CAMPO` (general, removido temporalmente)

Comparador genérico parametrizable. Lee el valor del campo apuntado por
`CampoRuta` y lo compara contra `Parametro2` usando el operador en `Parametro1`
(IGUAL, DISTINTO, MAYOR, MENOR, MAYOR_IGUAL, MENOR_IGUAL, EN_LISTA, NO_EN_LISTA,
EMPIEZA_CON, TERMINA_CON, CONTIENE). La regla DISPARA si la condición se cumple
(es decir, el manager describe el caso de error).

```csharp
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
        "NO_EN_LISTA"  => !valorComparar
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Any(v => string.Equals(v.Trim(), valorStr, StringComparison.OrdinalIgnoreCase)),
        "EMPIEZA_CON"  => valorStr.StartsWith(valorComparar, StringComparison.OrdinalIgnoreCase),
        "TERMINA_CON"  => valorStr.EndsWith(valorComparar, StringComparison.OrdinalIgnoreCase),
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

    // Caso especial: comparar fechas como número usando Ticks. Permite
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
```

**Cómo reactivar**: además de los pasos genéricos del final del documento, el
wizard `_WizardCrearGeneral.cshtml` tenía bloque dedicado con dropdown de los 11
operadores y hints contextuales para Parámetro 2 (`compararHints` JS object). Se
puede recuperar del commit `b9c7304`.

---

## Implementación — categoría (5 evaluadores extras eliminados)

Eliminados del switch de `EvaluarReglaCategoria` y del catálogo
`TipoReglaMetadata.Categoria`. Se conserva `AMOUNT_MIN_HORAS`.

### `AMOUNT_RANGO_HORAS`

Disparaba si `AmountInHours` estaba fuera del rango `[Param1, Param2]`.

```csharp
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
```

**Reemplazo**: combinar `AMOUNT_MIN_HORAS` (Param1=min) + `AMOUNT_MAX_HORAS`
(Param1=max) como dos reglas separadas.

### `FECHA_NO_FIN_SEMANA`

Disparaba si `FechaInicio` cae en sábado o domingo.

```csharp
private bool EvalCatFechaNoFinSemana(Solicitud s)
{
    if (s.detalles?.FechaInicio == null) return false;
    var dia = s.detalles.FechaInicio.Value.DayOfWeek;
    return dia == DayOfWeek.Saturday || dia == DayOfWeek.Sunday;
}
```

### `REQUIERE_COMENTARIO`

Disparaba si `CommentsNotes` estaba vacío. Equivalente a la regla de comentario
`COMMENT_OBLIGATORIO`, pero a nivel de categoría.

```csharp
private bool EvalCatRequiereComentario(Solicitud s)
{
    var comentario = s.detalles?.CommentsNotes;
    return string.IsNullOrWhiteSpace(comentario);
}
```

### `REQUIERE_COMENTARIO_LONGITUD`

Disparaba si la longitud de `CommentsNotes` era menor que `Param1`.

```csharp
private bool EvalCatRequiereComentarioLongitud(ReglaCategoria regla, Solicitud s)
{
    var comentario = s.detalles?.CommentsNotes ?? string.Empty;
    if (!int.TryParse(regla.Parametro1, out var min)) return false;
    return comentario.Trim().Length < min;
}
```

### `HORA_FIN_OBLIGATORIA`

Disparaba si la hora de fin no está implícita (no hay `HoraInicio` o
`AmountInHours` es nulo o ≤ 0).

```csharp
private bool EvalCatHoraFinObligatoria(Solicitud s)
{
    // Hora de fin se infiere de HoraInicio + AmountInHours; consideramos
    // que "tiene hora fin" cuando ambos campos estan presentes.
    var horaInicio = s.detalles?.HoraInicio;
    var horas = s.detalles?.AmountInHours;
    return horaInicio == null || horas == null || horas.Value <= 0;
}
```

---

## Cómo reactivar un evaluador

1. Copiar el método `private bool EvalXxx(...)` de este documento al fichero
   `Services/Validador_solicitud.cs`, ubicándolo junto a otros evaluadores
   numéricos/texto/fecha según corresponda.
2. Añadir la entrada al switch de `EvaluarRegla(...)`:
   ```csharp
   "FORMATO_NUEVO_TIPO" => EvalNuevoTipo(regla, s),
   ```
3. Registrar metadata en `Services/TipoReglaMetadata.cs` dentro del diccionario
   `Generales` (`TipoValidacion`, `EtiquetaHumana`, `Categoria`,
   `DescripcionAyuda`, `Ejemplo`, `UsaParametro1/2`, etc.).
4. Si quieres exponerlo en el wizard guiado, añadir una tarjeta en
   `Views/Reglas/_WizardCrearGeneral.cshtml` dentro del array `tiposDisponibles`.
5. Añadir el tipo a `SQL/AddCheckConstraintsTipoValidacion.sql` para que la BD
   lo acepte.
6. Re-ejecutar el script SQL de constraints en cada entorno.
