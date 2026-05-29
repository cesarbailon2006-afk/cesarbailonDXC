# Tolerancia a la pausa de Azure SQL Serverless

Azure SQL en tier **Serverless** entra en estado `AutoPaused` tras 1 hora de inactividad para ahorrar costes. La primera conexion despues de eso tarda **30 a 90 segundos** en levantar la BD. Sin proteccion, la app cruje con `SqlException: Connection Timeout Expired` (default de SqlClient = 30s).

Este documento describe las dos capas de defensa que tiene el proyecto.

## Capa 1 — Connection string con retries y timeout altos

Lo primero (y casi suficiente). En la connection string anadimos:

| Parametro | Valor recomendado | Que hace |
|-----------|-------------------|----------|
| `Connection Timeout` | `120` | Espera hasta 2 min para abrir la conexion inicial |
| `ConnectRetryCount` | `10` | Reintenta automaticamente hasta 10 veces si el primer intento falla |
| `ConnectRetryInterval` | `10` | Espera 10 segundos entre cada reintento |
| `Command Timeout` | `60` | Default para queries (algunas tardan al despertar la BD) |

**Tiempo total maximo de espera**: 120s (open) + 10 * 10s (retries) = **220 segundos** antes de rendirse, suficiente para el peor caso de auto-resume.

### Como aplicarlo

Edita el secret en **Key Vault** (o `appsettings.Development.json` en local):

```
ConnectionStrings--DefaultConnection
```

Valor (ejemplo, sustituye user/password por los tuyos):

```
Server=tcp:sqlt1.database.windows.net,1433;Initial Catalog=Project_DXC;Persist Security Info=False;User ID=Lira;Password=Lir@Caceres;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=120;Command Timeout=60;ConnectRetryCount=10;ConnectRetryInterval=10;
```

Los **4 parametros nuevos** estan al final. Los importantes son `Connection Timeout`, `ConnectRetryCount` y `ConnectRetryInterval`. `Command Timeout` no es estandar pero `Microsoft.Data.SqlClient >= 2.0` lo respeta como default para SqlCommand.

> **Para que tu compañero tambien se beneficie**: el secret esta en el Vault unico, asi que cuando actualices el valor del secret, su App Service tambien lee la nueva cadena al recargar config (cada 30 min por `ReloadInterval`, o al reiniciar).

### Aplicarlo en local

Si estas en dev y usas `appsettings.Development.json`, edita el campo `ConnectionStrings:DefaultConnection` con la misma cadena.

## Capa 2 — Pantalla amigable cuando los retries fallan

Si los 220 segundos no fueron suficientes (caso muy raro), un middleware captura el `SqlException` y redirige a una pantalla con auto-recarga:

- **Archivo**: `Filters/DatabasePausedMiddleware.cs`
- **Vista**: `Views/Home/DatabaseWakingUp.cshtml`
- **Action**: `HomeController.DatabaseWakingUp` (publico, no requiere sesion)

### Comportamiento

1. Cualquier request que dispare un `SqlException` con codigo `-2`, `40613`, `40197`, `40501`, `49918-49920` se redirige a `/Home/DatabaseWakingUp?from=<ruta-original>`.
2. La pantalla muestra un spinner y cuenta atras de 8 segundos.
3. Cuando llega a 0, recarga la URL original.
4. Si la BD aun no responde, el middleware redirige otra vez aqui (intento 2). Y asi hasta que responda.
5. Cuando la BD responde, la URL original carga normalmente y el usuario sigue.

### Codigos detectados

| Codigo | Significado |
|--------|-------------|
| `-2`   | Timeout |
| `40613` | Database not currently available (auto-paused, resuming) |
| `40197` | The service has encountered an error processing your request |
| `40501` | The service is currently busy |
| `49918, 49919, 49920` | Resource limits transitorios |

Si quieres anadir mas, edita `CodigosBdNoDisponible` en el middleware.

### Excepciones envueltas

`Microsoft.Data.SqlClient` a veces envuelve el `SqlException` real dentro de un `InvalidOperationException` (sobre todo cuando el error viene desde async). El middleware tambien captura esos casos via `ex.InnerException is SqlException`.

## Como probarlo

### Probar capa 1 (retries automaticos)

1. Pausa manualmente la BD en Azure Portal: SQL database > Compute + storage > Pause.
2. En la app web, navega a cualquier pagina. Tarda 30-90s, pero **carga sin errores** (los retries hacen su trabajo).

### Probar capa 2 (pantalla amigable)

1. Edita temporalmente `Connection Timeout` a `5` y `ConnectRetryCount` a `1` (te quedas con ~15s totales en vez de 220).
2. Pausa la BD.
3. Navega a la app: ahora SI te llevara a la pantalla de espera bonita.
4. Restaura los valores recomendados despues.

## Alternativas que NO se aplicaron y por que

- **Tier Provisioned**: la BD no se pausa, pero cuesta significativamente mas. Para un proyecto interno con uso esporadico, Serverless es lo correcto.
- **Cron job que haga `SELECT 1` cada 50 minutos** para evitar que la BD entre en pause: funciona, pero tiene coste no trivial (la BD nunca se pausa = factura constante). Va contra el motivo de elegir Serverless.
- **Polly + Azure SQL Resilience**: una libreria mas potente. Para los pocos codigos transitorios que nos importan, los retries built-in de SqlClient son suficientes y sin dependencia extra.
