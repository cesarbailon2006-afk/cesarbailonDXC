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
| **Gestión de Reglas** | Reglas de validación y categoría configurables en base de datos sin necesidad de redeployment. |

---

## Arquitectura y Tecnologías

### Backend
- **ASP.NET Core MVC (.NET 10)** — Framework principal.
- **Microsoft.Data.SqlClient** + **SqlBulkCopy** — Acceso a datos y carga masiva sobre SQL Server.
- **Patrón DAO** — Capa de acceso a datos desacoplada (`SolicitudDAO`, `EmpleadoDAO`, `ManagerDAO`, `EstadisticasDAO`, etc.).
- **IMemoryCache** — Caché en memoria para reglas de validación y catálogos de referencia, reduciendo consultas repetidas a BD.
- **HttpClient** — Integración con API externa Python/FastAPI (`apicomentario`) para detección de empresas en comentarios mediante NLP.
- **ClosedXML / EPPlus** — Lectura y generación de ficheros Excel.

### Frontend
- **Razor Views** (`.cshtml`) con layouts compartidos.
- **Bootstrap** + CSS personalizado.
- **JavaScript** — Lógica dinámica en formularios (habilitación/deshabilitación de campos según subtipo y código de pago).

### Autenticación y Seguridad
- **Microsoft Entra ID (Azure AD)** via `Microsoft.Identity.Web` con flujo OpenID Connect.
- Filtro `[Autenticado]` aplicado a todos los controladores protegidos.
- **ASP.NET Core Session** — Persistencia de `ManagerID` y `ManagerName` durante la sesión (TTL: 60 minutos).
- Control de acceso: solo usuarios registrados como managers en la BD pueden operar la aplicación.

### Base de Datos
- **SQL Server** — Almacén principal.
- Scripts de creación de tablas en `SQL/` (`CreateTables.sql`, `CreateReglasValidacion.sql`, `CreateReglasCategoria.sql`, `CreateReglasComentario.sql`).

---

## Estructura del Proyecto

```
Project_DXC/
├── Controllers/
│   ├── CargarExcelController.cs        # Importación de ficheros Excel
│   ├── SolicitudesPendientesController.cs  # Revisión y aprobación de solicitudes
│   ├── HistoricoController.cs          # Consulta del histórico
│   ├── EstadisticasController.cs       # KPIs y estadísticas
│   └── LoginController.cs             # Flujo de autenticación y acceso denegado
├── Models/
│   ├── DAO/                           # Capa de acceso a datos (patrón DAO)
│   ├── Solicitud.cs / DetalleSolicitud.cs
│   ├── Manager.cs / ReglaValidacion.cs / ReglaCategoria.cs
│   └── *ViewModel.cs                  # ViewModels por vista
├── Services/
│   ├── ExcelReaderService.cs          # Parseo de ficheros Excel de entrada
│   ├── ExportarExcelService.cs        # Generación de Excel de salida
│   └── Validador_solicitud.cs         # Motor de validación (reglas BD + API NLP)
├── Views/
│   ├── CargarExcel/
│   ├── SolicitudesPendientes/
│   ├── Historico/
│   ├── Estadisticas/
│   └── Shared/_Layout.cshtml
├── SQL/                               # Scripts DDL de la base de datos
├── wwwroot/                           # Recursos estáticos (CSS, JS)
└── Program.cs                         # Configuración de servicios y pipeline HTTP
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

-- 2. Reglas de validación
SQL/CreateReglasValidacion.sql
SQL/CreateReglasCategoria.sql
SQL/CreateReglasComentario.sql
```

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

## Licencia

Proyecto de uso interno corporativo. Todos los derechos reservados.
