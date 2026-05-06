# Project DXC — Gestión y Validación de Solicitudes de Empleados

Aplicación web corporativa desarrollada en **ASP.NET Core MVC (.NET 10)** que permite a los managers cargar, validar, gestionar y analizar solicitudes de empleados (guardias, intervenciones, horas extra, etc.) importadas desde archivos Excel.

---

## 📋 Tabla de Contenidos

- [Descripción General](#descripción-general)
- [Problema que Resuelve](#problema-que-resuelve)
- [Funcionalidades Principales](#funcionalidades-principales)
- [Arquitectura y Tecnologías](#arquitectura-y-tecnologías)
- [Estructura del Proyecto](#estructura-del-proyecto)
- [Configuración y Puesta en Marcha](#configuración-y-puesta-en-marcha)
- [Autenticación](#autenticación)
- [Documentación Adicional](#documentación-adicional)

---

## Descripción General

**Project DXC** centraliza el flujo de gestión de solicitudes de personal. Los managers importan ficheros Excel con solicitudes de empleados, el sistema las valida automáticamente contra un conjunto de reglas configurables en base de datos, y pone a disposición del manager una bandeja de solicitudes pendientes donde puede revisar, editar y aprobar cada registro antes de que pase al histórico.

---

## Problema que Resuelve

En entornos con gran volumen de solicitudes de empleados (guardias, ON-CALL, intervenciones, horas), el proceso manual de revisión es propenso a errores de formato, datos faltantes o inconsistencias entre campos. Esta aplicación:

- **Elimina la revisión manual campo a campo** mediante un motor de validación basado en reglas configurables.
- **Centraliza el histórico** de solicitudes procesadas con capacidad de búsqueda y filtrado avanzado.
- **Detecta automáticamente menciones de empresas** en los comentarios de las solicitudes usando una API de NLP externa.
- **Ofrece estadísticas por empleado y por empresa**, facilitando la toma de decisiones a los managers.

---

## Funcionalidades Principales

| Módulo | Descripción |
|---|---|
| **Cargar Excel** | Importación masiva de solicitudes desde `.xlsx`. Lectura, parseo y persistencia atómica (SqlBulkCopy + transacción). |
| **Solicitudes Pendientes** | Bandeja de solicitudes importadas pendientes de revisión. Permite editar campos, re-validar y aprobar/rechazar. Exportación a Excel. |
| **Validación Automática** | Motor de reglas configurables en BD (`ReglasValidacion`, `ReglasCategoria`). Valida formatos, rangos, campos obligatorios, subtipos válidos, empresas y coherencia entre campos (p. ej. `AmountInHours` vs categoría). Integración con API Python de análisis de comentarios. |
| **Histórico** | Consulta de solicitudes ya procesadas con filtros por fecha, trabajador, empresa, manager, subtipo y horas. Exportación a Excel. |
| **Estadísticas** | KPIs por empleado (total guardias, intervenciones, horas, media por guardia). Detalle por empresa y evolución temporal con gráficas. |
| **Gestión de Reglas** | CRUD completo de las 3 familias de reglas (generales, por categoría, comentarios) con wizards guiados de 3 pasos, modal experto, código auto-generado (`OBL-NNN`/`FMT-NNN`/`CAT-NNN`), reordenación drag-and-drop y bloqueo de reglas críticas. Cero redeployment. |
| **Auditoría de Reglas** | Trazabilidad completa de cada cambio (toggle, severidad, parámetros, crear, eliminar, duplicar) con JSON antes/después y razón obligatoria para los cambios sensibles. Cobertura dual: la app registra los cambios propios y los triggers SQL detectan cambios externos (deployments antiguos, scripts ad-hoc, otras herramientas) marcándolos con badge `EXTERNO`. |

---

## Arquitectura y Tecnologías

### Backend
- **ASP.NET Core MVC (.NET 10)** — Framework principal.
- **Microsoft.Data.SqlClient** + **SqlBulkCopy** — Acceso a datos y carga masiva sobre SQL Server.
- **Patrón DAO** — Capa de acceso a datos desacoplada (`SolicitudDAO`, `EmpleadoDAO`, `ManagerDAO`, `EstadisticasDAO`, etc.).
- **IMemoryCache** + **CacheInvalidator** — Caché en memoria con invalidación masiva por `CancellationChangeToken`. Las entradas dinámicas (`CmtApi_*`, `CmtIA_*` para resultados NLP por hash de comentario) se evictan en O(1) cuando se modifica una regla.
- **HttpClient** — Integración con API externa Python/FastAPI (`apicomentario`) para detección de empresas en comentarios mediante NLP. URL leída de configuración (`ApiComentario:BaseUrl` con fallback al endpoint productivo).
- **ClosedXML / EPPlus** — Lectura y generación de ficheros Excel.

### Validación y Auditoría
- **Motor de reglas dinámico** — `Validador_solicitud` resuelve reglas por `TipoValidacion` mediante `switch` y un catálogo declarativo (`TipoReglaMetadata`) que la UI consume para renderizar dropdowns con etiquetas humanas, descripciones, niveles de seguridad de edición y opciones predefinidas.
- **Catálogo de campos** — `CampoRutaCatalog` expone qué rutas (`detalles.AmountInHours`, `Empleado.NombreEmpleado`, etc.) puede apuntar una regla, sincronizado con `Validador_solicitud.ObtenerValor`.
- **Auditoría dual** — `AuditContextMarker` prefija cada `UPDATE/INSERT/DELETE` de las tablas `Reglas*` con `SET CONTEXT_INFO 0xCC`. Los triggers `tr_Reglas*_Audit` leen ese byte: si lo ven, asumen que la app ya escribió la fila de auditoría; si no, la insertan ellos con `ManagerName = '(externo o codigo antiguo)'`. Cobertura completa, sin doble contabilización.

### Filtros y Middleware
- **`[Autenticado]`** — Filtro de acción que verifica sesión activa y, si la sesión expiró, redirige a `/Login`. Aplicado a todos los controladores funcionales.
- **`DatabasePausedMiddleware`** — Captura los códigos de error de Azure SQL Serverless cuando la BD está despertando (~30-90 s tras 1 h de inactividad) y muestra una vista de espera amigable en lugar de un 500.

### Frontend
- **Razor Views** (`.cshtml`) con layouts compartidos.
- **Bootstrap** + CSS personalizado.
- **JavaScript** — Lógica dinámica en formularios (habilitación/deshabilitación de campos según subtipo y código de pago) y wizards modales de creación de reglas con validación paso a paso.

### Autenticación y Seguridad
- **Microsoft Entra ID (Azure AD)** via `Microsoft.Identity.Web` con flujo OpenID Connect.
- Filtro `[Autenticado]` aplicado a todos los controladores protegidos.
- **ASP.NET Core Session** — Persistencia de `ManagerID` y `ManagerName` durante la sesión (TTL: 60 minutos).
- Control de acceso: solo usuarios registrados como managers en la BD pueden operar la aplicación.
- **Antiforgery** — Tokens CSRF emitidos también vía header (`X-XSRF-TOKEN`) para los endpoints AJAX del CRUD de reglas.
- **Azure Key Vault** (opcional) — Soporte para inyectar secrets en runtime sin tocar `appsettings.json`. Ver `docs/KeyVault_Setup.md`.

### Base de Datos
- **SQL Server / Azure SQL** (incluye Azure SQL Serverless con auto-pause).
- Scripts DDL agrupados en `SQL/` con tres bloques:
  - **Creación inicial**: `CreateTables.sql`, `CreateReglasValidacion.sql`, `CreateReglasCategoria.sql`, `CreateReglasComentario.sql`, `CreateReglasAuditoria.sql`, `CreateSubtiposValidos.sql`.
  - **Evolución del esquema**: `AddCheckConstraintsTipoValidacion.sql`, `AddTriggersAuditoriaReglas.sql`, `AddRazonCambioAuditoria.sql`.
  - **Migraciones puntuales y revertidos**: `MigrarTiposValidacion_NumeroFecha.sql`, `MigrarRangoYFechaMinMax.sql`, `RevertirRangoYFechaMinMax.sql`, `LimpiarTiposObsoletos.sql`, `DropCheckConstraintsTipoValidacion.sql`, `CreatePrefijosEmpresa.sql`.

---

## Estructura del Proyecto

```
Project_DXC/
├── Controllers/
│   ├── CargarExcelController.cs            # Importación de ficheros Excel
│   ├── SolicitudesPendientesController.cs  # Revisión y aprobación de solicitudes
│   ├── HistoricoController.cs              # Consulta del histórico
│   ├── EstadisticasController.cs           # KPIs y estadísticas
│   ├── ReglasController.cs                 # CRUD + auditoría de reglas (3 familias)
│   ├── HomeController.cs                   # Dashboard de inicio
│   └── LoginController.cs                  # Flujo de autenticación y acceso denegado
├── Filters/
│   ├── AutenticadoAttribute.cs             # Verifica sesión + claim de manager
│   └── DatabasePausedMiddleware.cs         # UX de espera para Azure SQL Serverless
├── Models/
│   ├── DAO/                                # Capa de acceso a datos (patrón DAO)
│   │   ├── DbConnection.cs                 # Factory de SqlConnection
│   │   ├── SolicitudDAO.cs / DetalleSolicitudDAO.cs
│   │   ├── EmpleadoDAO.cs / ManagerDAO.cs
│   │   ├── HistoricoDAO.cs / EstadisticasDAO.cs
│   │   ├── ReglaValidacionDAO.cs / ReglaCategoriaDAO.cs / ReglaComentarioDAO.cs
│   │   ├── ReglaAuditoriaDAO.cs            # Trazabilidad de cambios en reglas
│   │   ├── SubtipoValidoDAO.cs / EmpresaValidaDAO.cs / CodigoDePagoDAO.cs
│   │   └── CurrentRequestStatusDAO.cs
│   ├── Solicitud.cs / DetalleSolicitud.cs
│   ├── Empleado.cs / Manager.cs
│   ├── ReglaValidacion.cs / ReglaCategoria.cs / ReglaComentario.cs
│   ├── ReglaAuditoria.cs                   # Entidad de auditoría
│   ├── ValidationError.cs                  # Resultado de una regla disparada
│   ├── ExtraccionResultado.cs              # DTO de la API NLP (empresa + comentario)
│   ├── SubtipoValido.cs / CodigoDePago.cs / CurrentRequestEstatus.cs
│   └── *ViewModel.cs                       # ViewModels por vista
├── Services/
│   ├── ExcelReaderService.cs               # Parseo de ficheros Excel de entrada
│   ├── ExportarExcelService.cs             # Generación de Excel de salida
│   ├── Validador_solicitud.cs              # Motor de validación (reglas BD + API NLP)
│   ├── TipoReglaMetadata.cs                # Catálogo declarativo de tipos de regla
│   ├── CampoRutaCatalog.cs                 # Catálogo de rutas de campo (sync con Validador)
│   ├── AuditContextMarker.cs               # Marca conexiones SQL para los triggers de auditoría
│   ├── CacheInvalidator.cs                 # Invalidación masiva de caches dinámicas
│   ├── TipoValidacionConstraintSync.cs     # Sync de CHECK constraints con el catálogo
│   └── EvaluadoresEliminados.md            # Bitácora de evaluadores retirados (con código original)
├── Views/
│   ├── CargarExcel/                        # Importación
│   ├── SolicitudesPendientes/              # Bandeja + edición + validación
│   ├── Historico/                          # Consulta histórica
│   ├── Estadisticas/                       # KPIs por empleado y empresa
│   ├── Reglas/                             # Admin de reglas
│   │   ├── Index.cshtml                    # 4 pestañas: generales / categoría / comentarios / auditoría
│   │   ├── _ModalCrearGeneral.cshtml       # Modal "experto" (form completo en 1 pantalla)
│   │   ├── _ModalCrearCategoria.cshtml
│   │   ├── _ModalCrearComentario.cshtml
│   │   ├── _ModalParametros.cshtml         # Edición de parámetros con razón obligatoria
│   │   ├── _WizardCrearGeneral.cshtml      # Wizard guiado de 3 pasos
│   │   ├── _WizardCrearCategoria.cshtml
│   │   └── _WizardCrearComentario.cshtml
│   ├── Home/ / Login/
│   └── Shared/_Layout.cshtml
├── SQL/                                    # Scripts DDL + migraciones (ver sección Base de Datos)
├── docs/                                   # Documentación complementaria
│   ├── KeyVault_Setup.md
│   ├── BD_Pausada.md
│   └── CRUD_Reglas.md
├── wwwroot/                                # Recursos estáticos (CSS, JS)
└── Program.cs                              # Configuración de servicios y pipeline HTTP
```

---

## Configuración y Puesta en Marcha

### Prerrequisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server (local o remoto)
- Tenant de Azure AD con registro de aplicación configurado

### 1. Base de Datos

Ejecuta los scripts en el siguiente orden desde `SQL/`:

```sql
-- 1. Tablas principales
SQL/CreateTables.sql

-- 2. Catálogos auxiliares
SQL/CreateSubtiposValidos.sql

-- 3. Reglas de validación (3 familias + auditoría)
SQL/CreateReglasValidacion.sql
SQL/CreateReglasCategoria.sql
SQL/CreateReglasComentario.sql
SQL/CreateReglasAuditoria.sql

-- 4. Auditoría dual app + triggers SQL
SQL/AddTriggersAuditoriaReglas.sql
SQL/AddRazonCambioAuditoria.sql

-- 5. (Opcional) Endurecer con CHECK constraints
SQL/AddCheckConstraintsTipoValidacion.sql
```

> Si ya tenías una versión previa de la BD, mira la sección **Migraciones puntuales y revertidos** en [Estructura del Proyecto](#estructura-del-proyecto). Hay scripts para portar tipos antiguos (`RANGO_MAX`, `FECHA_MINIMA`, `FECHA_MAXIMA`) a sus reemplazos sin perder reglas, y un script de revertido por si necesitas volver atrás.

### 2. Configuración (`appsettings.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=TU_SERVIDOR;Database=TU_BD;Trusted_Connection=True;"
  },
  "AzureAd": {
    "Instance": "https://login.microsoftonline.com/",
    "Domain": "tu-dominio.onmicrosoft.com",
    "TenantId": "TU_TENANT_ID",
    "ClientId": "TU_CLIENT_ID",
    "ClientSecret": "TU_CLIENT_SECRET",
    "CallbackPath": "/signin-oidc"
  }
}
```

### 3. Ejecutar

```bash
dotnet restore
dotnet run
```

---

## Autenticación

El acceso está protegido mediante **Microsoft Entra ID (Azure AD)**. Al iniciar sesión:

1. El usuario se autentica con su cuenta corporativa.
2. Se verifica que su email esté registrado como manager en la base de datos.
3. Si no está registrado, se redirige a una página de acceso denegado.
4. Las cuentas externas al tenant son rechazadas automáticamente (códigos `AADSTS50020` / `AADSTS50178`).

---

## Documentación Adicional

Documentación complementaria en la carpeta [`docs/`](./docs/):

| Documento | Contenido |
|---|---|
| [`docs/CRUD_Reglas.md`](./docs/CRUD_Reglas.md) | Guía funcional del módulo de administración de reglas: wizards de creación, edición de parámetros con razón obligatoria, auditoría dual app + triggers, y patrón de invalidación de caché. |
| [`docs/KeyVault_Setup.md`](./docs/KeyVault_Setup.md) | Configuración opcional de Azure Key Vault para inyectar secrets en producción sin tocar `appsettings.json` (claves `ConnectionStrings--DefaultConnection`, `ApiComentario--BaseUrl`, etc.). |
| [`docs/BD_Pausada.md`](./docs/BD_Pausada.md) | Comportamiento esperado y tuning del flujo cuando la BD Azure SQL Serverless está dormida (timeouts, reintentos, `DatabasePausedMiddleware`). |
| [`Services/EvaluadoresEliminados.md`](./Services/EvaluadoresEliminados.md) | Bitácora de evaluadores que se han retirado del motor con su código original preservado, instrucciones de cómo reactivar uno y migración recomendada para reglas existentes en BD. |

---

## Licencia

Proyecto de uso interno corporativo. Todos los derechos reservados.
