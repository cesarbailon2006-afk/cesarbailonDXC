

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
// Forzar que appsettings.json sea la fuente unica de config local
// =========================================================
// Quitamos el provider de appsettings.Development.json para que la
// connection string venga SIEMPRE de appsettings.json (committed),
// independientemente de si hay o no un appsettings.Development.json
// en el portatil del dev. Esto evita la situacion clasica "a mi me
// funciona porque tengo la cadena en Development.json y no la del
// resto del equipo".
var devJsonSource = builder.Configuration.Sources
    .OfType<JsonConfigurationSource>()
    .FirstOrDefault(s => string.Equals(s.Path, "appsettings.Development.json",
                                        StringComparison.OrdinalIgnoreCase));
if (devJsonSource != null)
{
    builder.Configuration.Sources.Remove(devJsonSource);
    Console.WriteLine("[Config] Provider 'appsettings.Development.json' eliminado del chain. La connection string se lee de appsettings.json.");
}

// =========================================================
// Azure Key Vault — OPCIONAL
// =========================================================
// Si KeyVault:Uri esta configurado se intenta cargar el Vault y los
// secretos del Vault TIENEN PRIORIDAD sobre appsettings.json (porque
// el provider del Vault se anade despues en el chain). Si esta vacio,
// o si la autenticacion contra el Vault falla por cualquier motivo,
// la app sigue arrancando con la connection string de appsettings.json.
//
// Esto da una matriz simple:
//   - Dev local (KeyVault:Uri = "" en appsettings.json) -> usa appsettings.json
//   - App Service prod con MI + rol "Key Vault Secrets User" -> usa Vault
//   - App Service prod sin MI -> usa appsettings.json (se loguea warning)
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
{
    try
    {
        // ClientSecretCredential si tenemos los 3 valores del App Registration,
        // si no DefaultAzureCredential (Managed Identity / az login / etc.).
        var kvTenantId     = builder.Configuration["KeyVault:TenantId"];
        var kvClientId     = builder.Configuration["KeyVault:ClientId"];
        var kvClientSecret = builder.Configuration["KeyVault:ClientSecret"];

        Azure.Core.TokenCredential vaultCredential;
        if (!string.IsNullOrWhiteSpace(kvTenantId)
            && !string.IsNullOrWhiteSpace(kvClientId)
            && !string.IsNullOrWhiteSpace(kvClientSecret))
        {
            vaultCredential = new ClientSecretCredential(kvTenantId, kvClientId, kvClientSecret);
            Console.WriteLine($"[KeyVault] Auth: ClientSecretCredential (App Registration {kvClientId}).");
        }
        else
        {
            vaultCredential = new DefaultAzureCredential();
            Console.WriteLine("[KeyVault] Auth: DefaultAzureCredential (Managed Identity / az login).");
        }

        builder.Configuration.AddAzureKeyVault(
            new Uri(keyVaultUri),
            vaultCredential,
            new AzureKeyVaultConfigurationOptions
            {
                ReloadInterval = TimeSpan.FromMinutes(30)
            });
        Console.WriteLine($"[KeyVault] Secretos cargados desde '{keyVaultUri}'. Sobrescriben los de appsettings.json si coinciden.");
    }
    catch (Exception ex)
    {
        // Fallo del Vault NO debe tumbar la app: se sigue con appsettings.json.
        Console.WriteLine($"[KeyVault] No se pudo cargar '{keyVaultUri}': {ex.GetType().Name}: {ex.Message}. La app continua con appsettings.json.");
    }
}
else
{
    Console.WriteLine("[KeyVault] KeyVault:Uri vacio. La app usa solo la config de appsettings.json.");
}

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

// La connection string viene de:
//   1. Key Vault (si KeyVault:Uri esta configurado y la auth funciona)
//   2. appsettings.json -> ConnectionStrings:DefaultConnection
// El provider de appsettings.Development.json se elimino arriba para
// garantizar que todos los devs lean la misma cadena committeada.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection no se encontro. " +
        "Anadelo en appsettings.json o configura KeyVault:Uri con un Vault que " +
        "contenga el secreto 'ConnectionStrings--DefaultConnection'.");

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
