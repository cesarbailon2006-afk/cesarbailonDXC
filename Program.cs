

using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

var builder = WebApplication.CreateBuilder(args);

// =========================================================
// Rama Test_vault — sin fallback a appsettings.Development.json
// =========================================================
// Quitamos el provider de appsettings.Development.json para garantizar
// que los secretos (connection string SQL) provienen UNICAMENTE de
// Azure Key Vault. Si el Vault no responde, la app debe fallar de forma
// explicita en lugar de caer al archivo local con credenciales antiguas.
// appsettings.json sigue cargandose porque solo contiene identificadores
// publicos (TenantId, ClientId, KeyVault Uri, ApiComentario URL).
var devJsonSource = builder.Configuration.Sources
    .OfType<JsonConfigurationSource>()
    .FirstOrDefault(s => string.Equals(s.Path, "appsettings.Development.json",
                                        StringComparison.OrdinalIgnoreCase));
if (devJsonSource != null)
{
    builder.Configuration.Sources.Remove(devJsonSource);
    Console.WriteLine("[Test_vault] Provider 'appsettings.Development.json' eliminado del chain de configuracion.");
}

// =========================================================
// Azure Key Vault — OBLIGATORIO en la rama Test_vault
// =========================================================
// Esta rama existe para validar que la app puede leer los secretos
// (connection string SQL, etc.) EXCLUSIVAMENTE desde Azure Key Vault.
// A diferencia de Lira_p3, aqui:
//   1. KeyVault:Uri es obligatorio (throw si esta vacio).
//   2. El registro del provider NO se envuelve en try/catch: si la
//      autenticacion falla (sin `az login`, sin RBAC, etc.) la app
//      NO arranca y muestra el error de DefaultAzureCredential.
//   3. El provider de appsettings.Development.json ya fue eliminado
//      arriba, asi que no hay forma de que un secreto se cuele desde
//      un archivo local.
//
// DefaultAzureCredential resuelve la credencial automaticamente:
//   - App Service / Container Apps -> Managed Identity
//   - Visual Studio / VS Code      -> cuenta logueada
//   - Local CLI                    -> `az login`
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (string.IsNullOrWhiteSpace(keyVaultUri))
{
    throw new InvalidOperationException(
        "KeyVault:Uri no esta configurado. En la rama Test_vault es obligatorio. " +
        "Define KeyVault:Uri en appsettings.json o KeyVault__Uri como variable de entorno.");
}

// =========================================================
// Eleccion de credencial para autenticarse contra el Vault
// =========================================================
// Dos modos posibles:
//
//   A) ClientSecretCredential (Service Principal "el programa como si mismo")
//      Si estan los 3 valores KeyVault:TenantId + KeyVault:ClientId +
//      KeyVault:ClientSecret en config, autenticamos con un App Registration
//      previamente creado en el tenant del Vault. Esto NO depende de quien
//      este logueado en Visual Studio ni de `az login`, asi que funciona
//      cuando el dev tiene una cuenta en un tenant distinto al del Vault
//      (caso tipico: Vault en cuenta personal, portatil de empresa con
//      cuenta corporativa).
//
//   B) DefaultAzureCredential (fallback)
//      Si falta cualquiera de los 3 valores, caemos al chain estandar:
//        - App Service / Container Apps -> Managed Identity
//        - Visual Studio / VS Code      -> cuenta logueada
//        - CLI                          -> `az login`
//      En produccion la opcion preferida es Managed Identity (cero secretos);
//      en local el SP es lo mas robusto.
//
// SEGURIDAD: ClientId y TenantId son identificadores publicos (equivalente
// a un email + dominio) y viven en appsettings.json committed. ClientSecret
// es secreto y debe venir de variable de entorno (`KeyVault__ClientSecret`)
// o, en App Service productivo, de Configuration > Application Settings.
var kvTenantId     = builder.Configuration["KeyVault:TenantId"];
var kvClientId     = builder.Configuration["KeyVault:ClientId"];
var kvClientSecret = builder.Configuration["KeyVault:ClientSecret"];

Azure.Core.TokenCredential vaultCredential;
if (!string.IsNullOrWhiteSpace(kvTenantId)
    && !string.IsNullOrWhiteSpace(kvClientId)
    && !string.IsNullOrWhiteSpace(kvClientSecret))
{
    vaultCredential = new ClientSecretCredential(kvTenantId, kvClientId, kvClientSecret);
    Console.WriteLine(
        $"[Test_vault] Auth Vault: ClientSecretCredential " +
        $"(App Registration {kvClientId} en tenant {kvTenantId}).");
}
else
{
    vaultCredential = new DefaultAzureCredential();
    Console.WriteLine(
        "[Test_vault] Auth Vault: DefaultAzureCredential " +
        "(Managed Identity / cuenta logueada / az login).");
}

Console.WriteLine($"[Test_vault] Cargando secretos desde Key Vault '{keyVaultUri}' (sin fallback local).");
builder.Configuration.AddAzureKeyVault(
    new Uri(keyVaultUri),
    vaultCredential,
    new AzureKeyVaultConfigurationOptions
    {
        ReloadInterval = TimeSpan.FromMinutes(30)
    });

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddMicrosoftIdentityUI();

// Permitir que el token antiforgery venga por header cuando el request es JSON
// (los endpoints de reorder envian application/json, no form-data).
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

// Cache en memoria para datos de referencia (reglas, subtipos, empresas)
builder.Services.AddMemoryCache();

// Configurar sesion para mantener ManagerID/ManagerName
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Configurar autenticacion con Azure AD (Microsoft Entra ID)
builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));

// PostConfigure garantiza que nuestros handlers se registren DESPUES de los de Microsoft Identity Web,
// permitiendo encadenarlos en lugar de sobrescribirlos.
builder.Services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    // Guardar los handlers existentes de Microsoft Identity Web para encadenarlos
    var handlerOriginalRedirect = options.Events.OnRedirectToIdentityProvider;
    var handlerOriginalTokenValidated = options.Events.OnTokenValidated;
    var handlerOriginalRemoteFailure = options.Events.OnRemoteFailure;

    // Capturar errores de Azure AD (ej. cuentas personales/externas rechazadas por el tenant)
    options.Events.OnRemoteFailure = async context =>
    {
        if (context.Failure?.Message?.Contains("AADSTS50020") == true
            || context.Failure?.Message?.Contains("AADSTS50178") == true)
        {
            context.Response.Redirect("/Login/AccessDenied?reason=external");
            context.HandleResponse();
            return;
        }

        if (handlerOriginalRemoteFailure != null)
            await handlerOriginalRemoteFailure(context);
    };

    options.Events.OnRedirectToIdentityProvider = async context =>
    {
        // Ejecutar primero el handler de Microsoft Identity Web (maneja nonce, state, etc.)
        if (handlerOriginalRedirect != null)
            await handlerOriginalRedirect(context);

        // Si el Challenge incluye prompt (ej. select_account), forzar selector de cuentas
        if (context.Properties.Items.TryGetValue("prompt", out var prompt))
        {
            context.ProtocolMessage.Prompt = prompt;
            // Limpiar login_hint para que Microsoft no pre-seleccione la cuenta anterior
            context.ProtocolMessage.LoginHint = null;
            context.ProtocolMessage.DomainHint = null;
        }
    };

    options.Events.OnTokenValidated = async context =>
    {
        // Ejecutar primero el handler de Microsoft Identity Web
        if (handlerOriginalTokenValidated != null)
            await handlerOriginalTokenValidated(context);

        var email = context.Principal?.FindFirst("preferred_username")?.Value
                 ?? context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

        if (string.IsNullOrEmpty(email))
        {
            context.Fail("No se encontro el email en el token de Azure AD.");
            return;
        }

        var serviceProvider = context.HttpContext.RequestServices;
        var managerDAO = serviceProvider.GetRequiredService<ManagerDAO>();
        var manager = await managerDAO.ObtenerPorEmailAsync(email);

        if (manager == null)
        {
            // Usuario autenticado en Azure AD pero NO es un manager reconocido
            var identity = context.Principal?.Identity as System.Security.Claims.ClaimsIdentity;
            identity?.AddClaim(new System.Security.Claims.Claim("ManagerLookupFailed", "true"));
        }
        else
        {
            // Popular sesion con los datos del manager
            context.HttpContext.Session.SetInt32("ManagerID", manager.ManagerID);
            context.HttpContext.Session.SetString("ManagerName", manager.ManagerName ?? "Manager");
        }
    };
});

// En Test_vault la connection string DEBE venir del Key Vault.
// Si no se cargo, lanzamos error explicativo en vez de NullReferenceException.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection no se cargo desde Key Vault. " +
        "Verifica que el secreto 'ConnectionStrings--DefaultConnection' exista en el " +
        "Vault configurado en KeyVault:Uri y que la identidad actual (Managed Identity " +
        "en Azure / `az login` en local) tenga el rol 'Key Vault Secrets User'.");

// Registrar la base de datos
builder.Services.AddSingleton(new ProyectoExcel.Models.DAO.DbConnection(connectionString));

// Registramos el servicio que lee el Excel
builder.Services.AddScoped<ExcelReaderService>();

// Registrar servicio para exportar a Excel desde MySQL
builder.Services.AddScoped<ExportarExcelService>();

// Registrar servicio de validacion de solicitudes
builder.Services.AddScoped<Validador_solicitud>();

//  DAOs
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaValidacionDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.SubtipoValidoDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaCategoriaDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ManagerDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.EmpleadoDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.DetalleSolicitudDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.SolicitudDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.HistoricoDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.EstadisticasDAO>();

builder.Services.AddScoped<ProyectoExcel.Models.DAO.EmpresaValidaDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaComentarioDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaAuditoriaDAO>();

// Lectura de PrefijosEmpresa y CRUD de ProyectosCliente para el arbol de
// "Estadisticas > Por Cliente" (plantilla, sin evaluador CMT-009 activo).
builder.Services.AddScoped<ProyectoExcel.Models.DAO.PrefijoEmpresaDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ProyectoClienteDAO>();

builder.Services.AddScoped<ProyectoExcel.Models.DAO.CurrentRequestStatusDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.CodigoDePagoDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaComentarioDAO>();

// Servicio que sincroniza los CHECK constraints de las 3 tablas de reglas
// con la lista actual de tipos en TipoReglaMetadata (al arranque de la app).
builder.Services.AddScoped<TipoValidacionConstraintSync>();

// Invalidador de cache compartido. Singleton porque mantiene un
// CancellationTokenSource interno que vive mas alla de una peticion HTTP.
// Lo disparan los DAO cuando hay writes; lo consultan los servicios al
// cachear (AddExpirationToken).
builder.Services.AddSingleton<CacheInvalidator>();


// URL del servidor Python (API de comentarios). Se lee de la jerarquia normal
// de configuracion:
//   - Azure Key Vault: secreto `ApiComentario--BaseUrl`
//   - appsettings.Development.json (dev local): seccion `ApiComentario:BaseUrl`
//   - variable de entorno: `ApiComentario__BaseUrl`
// Fallback al endpoint productivo conocido si nada esta configurado, para que
// la app no crashee si un dev olvida el setting.
var apiComentarioBaseUrl = builder.Configuration["ApiComentario:BaseUrl"]
    ?? "https://apicomentario-bybxabevb6gkg6am.spaincentral-01.azurewebsites.net/";

builder.Services.AddHttpClient<Validador_solicitud>(client =>
{
    client.BaseAddress = new Uri(apiComentarioBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5); // evita que un cuelgue de la API Python bloquee la pantalla
});

// =========================================================
// Forwarded Headers — necesario al correr tras Azure Container Apps,
// App Service, AGW u otros proxies que terminan TLS en el ingress.
// Sin esto, Request.Scheme dentro del contenedor es "http" porque el
// ingress llega por HTTP plano. Eso provoca que Microsoft.Identity.Web
// construya el redirect_uri con http:// en vez de https://, y Entra
// rechaza la peticion con AADSTS50011 (redirect URI mismatch).
// KnownNetworks/Proxies vacios = confiar en cualquier proxy intermedio
// (en ACA estamos detras de Envoy, que ya valida la cadena de confianza).
// =========================================================
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// =========================================================
// Sync de CHECK constraints al arrancar — DESACTIVADO
// -------------------------------------------------------
// Antes regenerabamos los CHECK constraints (CK_Reglas*_TipoValidacion)
// para reconciliar la lista de tipos en BD con la registrada en
// TipoReglaMetadata. Se desactivo porque cuando varios deployments con
// distintas versiones del catalogo coexisten, el constraint quedaba
// "fijado" a la lista del ultimo en arrancar y bloqueaba inserciones
// validas desde otros deployments. Los constraints en BD se eliminan
// con SQL/DropCheckConstraintsTipoValidacion.sql.
//
// Las otras 4 capas anti-zombie siguen activas: catalogo en codigo,
// validacion en POST de los endpoints Crear*, banner de auditoria
// oportunista y endpoint manual /Reglas/AuditarZombies.
//
// Para re-habilitar: descomentar el bloque de abajo y ejecutar
// SQL/AddCheckConstraintsTipoValidacion.sql una vez (luego se mantiene
// solo por el sync en cada arranque).
// =========================================================
// using (var scope = app.Services.CreateScope())
// {
//     var sync = scope.ServiceProvider.GetRequiredService<TipoValidacionConstraintSync>();
//     await sync.SincronizarAsync();
// }

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Aplicar Forwarded Headers ANTES de UseHttpsRedirection para que el
// schema reportado por el ingress (X-Forwarded-Proto: https) se propague.
// Esto es lo que hace que el redirect_uri se construya como https://...
// y Entra ID no rechace el login con AADSTS50011.
app.UseForwardedHeaders();

app.UseHttpsRedirection();
app.UseRouting();

// Captura SqlException de "BD pausada" y redirige a una pantalla de espera
// con auto-recarga, en vez de mostrar un 500. Va DESPUES de UseRouting para
// tener context.Request.Path resuelto, y ANTES de Session/Auth porque
// Microsoft Identity Web tambien ataca SQL en OnTokenValidated.
app.UseMiddleware<ProyectoExcel.Filters.DatabasePausedMiddleware>();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
