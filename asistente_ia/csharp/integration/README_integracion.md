# Integración del Asistente IA en Project_DXC

Esta carpeta contiene los **patches y ficheros nuevos** que hay que aplicar
sobre el proyecto `Project_DXC` para que la pantalla de Solicitudes
Pendientes muestre las tarjetas de sugerencia de la IA en lugar de los iconos
opacos actuales.

> Antes de aplicar nada: tener el microservicio Python corriendo
> (`docker compose up` en la raíz de `asistente_ia/`) y comprobar que
> `http://localhost:8000/health` responde `ok`.

## Orden exacto de cambios

### 1. Copiar ficheros nuevos al proyecto

| Origen (esta carpeta) | Destino en `Project_DXC` |
|-----------------------|--------------------------|
| `../SugerenciaIA.cs` | `Models/SugerenciaIA.cs` |
| `../AsistenteValidacionService.cs` | `Services/AsistenteValidacionService.cs` |
| `ErrorConSugerenciaViewModel.cs` | `Models/ErrorConSugerenciaViewModel.cs` |
| `_SugerenciaIaPartial.cshtml` | `Views/SolicitudesPendientes/_SugerenciaIaPartial.cshtml` |
| `sugerencia-ia.css` | `wwwroot/css/sugerencia-ia.css` |
| `sugerencia-ia.js` | `wwwroot/js/sugerencia-ia.js` |

### 2. Fusionar el `appsettings.json`

Abrir `appsettings.json` y añadir la sección `ApiAsistente` (ver
`../appsettings.partial.json`):

```json
"ApiAsistente": {
  "BaseUrl": "http://localhost:8000/"
}
```

### 3. Aplicar los patches sobre ficheros existentes

Cada patch tiene los bloques nuevos marcados con
`// <<< NUEVO` y `// >>> FIN NUEVO`. Solo hay que copiar esos bloques al
fichero real, en el mismo sitio.

| Patch | Aplica a |
|-------|----------|
| `Program_patch.cs` | `Program.cs` |
| `SolicitudesPendientesController_patch.cs` | `Controllers/SolicitudesPendientesController.cs` |
| `Index_cshtml_patch.cshtml` | `Views/SolicitudesPendientes/Index.cshtml` |

### 4. Aplicar los SQL en MySQL

```bash
mysql -u root -p validador_solicitud_db < ../sql/01_solicitudesauditoria.sql
mysql -u root -p validador_solicitud_db < ../sql/02_sugerencias_feedback.sql
```

### 5. Métodos que hay que añadir al `SolicitudDAO` existente

El controller llama a tres métodos nuevos del DAO. Si aún no existen,
añadirlos con esta firma:

```csharp
Task<bool> ActualizarCampoAsync(int idSolicitud, int? idDetalle, string campo, string valor);
Task RegistrarAuditoriaAsync(AuditoriaSolicitud audit);
Task RegistrarFeedbackAsync(SugerenciaFeedback feedback);
```

`AuditoriaSolicitud` y `SugerenciaFeedback` son DTOs simples que mapean a las
tablas `solicitudesauditoria` y `sugerencias_feedback`. Los podéis ubicar en
`Models/Auditoria.cs`.

### 6. Compilar y probar

```bash
dotnet build
dotnet run
```

Abrir `https://localhost:7048/SolicitudesPendientes` y verificar:

1. Las filas con error muestran ahora **tarjetas** en lugar de iconos.
2. La tarjeta dice "Sugerencia: ..." con un porcentaje de confianza.
3. Pulsar **Aplicar sugerencia** → la tarjeta se pone verde con un check, y
   el valor en BD se actualiza.
4. En MySQL: `SELECT * FROM solicitudesauditoria ORDER BY FechaAccion DESC LIMIT 5;`
   debe mostrar el cambio recién hecho.

## Degradación elegante

Si el microservicio Python está caído, el `AsistenteValidacionService`
devuelve `null` con un timeout de 5 segundos. En ese caso la tarjeta se
pinta sin la zona "Sugerencia" y con un texto "La IA no encontró una
sugerencia con confianza suficiente". **No se rompe la pantalla.**

## Métricas (extra)

Una vez en producción, el dashboard de Estadísticas puede consultar la
vista `vw_tasa_aceptacion_ia` para ver cuántas sugerencias acepta el
manager por campo y por método (fuzzy/embedding/clasificador). Es la mejor
señal para decidir qué umbrales ajustar.

## Roadmap tras el MVP

- Capa 3 entrenada con datos reales (cuando `solicitudesauditoria` tenga
  >200 filas por campo).
- Botón "Aplicar a todos los iguales" — si el mismo error aparece N veces,
  un solo clic los corrige todos.
- Notificaciones al empleado: "El manager te corrigió el campo X". Reutiliza
  la columna `CommentsNotes` que ya existe en `detallesolicitud`.
