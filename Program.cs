using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration.Json;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

var builder = WebApplication.CreateBuilder(args);

// =========================================================
// Forzar que appsettings.json sea la fuente unica de config local
// =========================================================
// En esta rama (Practicas_DXC_primer_año) usamos MySQL local, asi que NO
// hay Key Vault ni Managed Identity. Toda la config viene del appsettings.json
// committeado. Quitamos appsettings.Development.json del chain para que todos
// los devs lean exactamente la misma connection string (evita el clasico
// "a mi me funciona porque tengo otra cadena en Development.json").
var devJsonSource = builder.Configuration.Sources
    .OfType<JsonConfigurationSource>()
    .FirstOrDefault(s => string.Equals(s.Path, "appsettings.Development.json",
                                        StringComparison.OrdinalIgnoreCase));
if (devJsonSource != null)
{
    builder.Configuration.Sources.Remove(devJsonSource);
    Console.WriteLine("[Config] Provider 'appsettings.Development.json' eliminado del chain. La connection string se lee de appsettings.json.");
}

// Add services to the container.
builder.Services.AddControllersWithViews();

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

// La connection string apunta a MySQL local (127.0.0.1:3306, BD validador_solicitud_db).
// Se lee del appsettings.json committeado. Si quieres usar otra cadena en local
// sin tocar el repo, exporta la env var:
//   ConnectionStrings__DefaultConnection="Server=...;User Id=...;Password=...;Database=..."
// y el sistema de Configuration de .NET la pisara automaticamente.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection no se encontro. " +
        "Anadelo en appsettings.json o exporta la env var ConnectionStrings__DefaultConnection.");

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
builder.Services.AddScoped<ProyectoExcel.Models.DAO.RegistroAuditoriaDAO>();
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
// Asistente IA — microservicio local (Python/FastAPI) que devuelve
// sugerencias de correccion para los errores del validador.
// Mismo patron que ApiComentario: HttpClient inyectado, timeout corto,
// degradacion elegante si el servicio esta caido.
// =========================================================
var apiAsistenteBaseUrl = builder.Configuration["ApiAsistente:BaseUrl"]
    ?? "http://localhost:8000/";

builder.Services.AddHttpClient<AsistenteValidacionService>(client =>
{
    client.BaseAddress = new Uri(apiAsistenteBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Forwarded Headers — para que la app respete el scheme real (https) cuando
// corre detras de un proxy/ingress que termina TLS (App Service, ACA, etc.).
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
app.UseForwardedHeaders();

app.UseHttpsRedirection();
app.UseRouting();

// Captura SqlException de "BD pausada" y redirige a una pantalla de espera
// con auto-recarga, en vez de mostrar un 500. Va DESPUES de UseRouting para
// tener context.Request.Path resuelto, y ANTES de Session.
app.UseMiddleware<ProyectoExcel.Filters.DatabasePausedMiddleware>();

app.UseSession();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
