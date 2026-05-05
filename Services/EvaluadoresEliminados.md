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
| Reduccion 17→17 (este commit) | eliminados | `FORMATO_FECHA_PASADA`, `FORMATO_FECHA_FUTURA_DIAS` |

Tras estos cambios el catálogo general queda con **17 evaluadores**: 13 alineados
1:1 con main + 4 extras propios de Lira_pruebas (`FORMATO_RANGO_MIN`,
`FORMATO_SOLO_DIGITOS`, `FORMATO_FECHA_POSTERIOR_A_CAMPO`, `COMPARAR_CAMPO`).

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
