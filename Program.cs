

using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

var builder = WebApplication.CreateBuilder(args);

// =========================================================
// Azure Key Vault
// =========================================================
// Si KeyVault:Uri esta configurado (App Service o dev con variable de entorno),
// cargamos los secretos del Vault como provider de configuracion. Los nombres
// de secreto usan "--" en lugar de ":" (ej. ConnectionStrings--DefaultConnection).
// DefaultAzureCredential resuelve la credencial automaticamente:
//   - App Service -> Managed Identity
//   - Visual Studio / VS Code -> cuenta logueada
//   - Local CLI -> `az login`
// Si no hay Uri, seguimos con appsettings/user-secrets/env vars habituales.
//
// El try/catch hace que el Vault sea OPCIONAL: si el dev local no tiene rol
// RBAC en el Vault (o no esta logueado), la app no crashea. Loguea un warning
// y continua con appsettings.Development.json + variables de entorno. En
// produccion con Managed Identity correctamente configurada, el catch nunca
// dispara, asi que no enmascara errores reales.
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
{
    try
    {
        builder.Configuration.AddAzureKeyVault(
            new Uri(keyVaultUri),
            new DefaultAzureCredential(),
            new AzureKeyVaultConfigurationOptions
            {
                ReloadInterval = TimeSpan.FromMinutes(30)
            });
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"[KeyVault] No se pudo conectar al Vault '{keyVaultUri}'. " +
            $"La app continuara con la config local (appsettings.json + appsettings.Development.json). " +
            $"Causa: {ex.GetType().Name}: {ex.Message}");
        Console.WriteLine(
            "[KeyVault] Si esto pasa en produccion, revisa la Managed Identity y el rol 'Key Vault Secrets User'. " +
            "Si esto pasa en local, haz `az login` con cuenta autorizada o pon `KeyVault:Uri = \"\"` en " +
            "appsettings.Development.json para forzar el uso de secretos locales.");
    }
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

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")!;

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
