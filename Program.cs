

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddMicrosoftIdentityUI();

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

builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    options.Events.OnRedirectToIdentityProvider = context =>
    {
        // Si el Challenge incluye prompt=select_account, forzar selector de cuentas
        if (context.Properties.Items.TryGetValue("prompt", out var prompt))
        {
            context.ProtocolMessage.Prompt = prompt;
        }
        return Task.CompletedTask;
    };

    options.Events.OnTokenValidated = async context =>
    {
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
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ReglaComentarioDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.ManagerDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.EmpleadoDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.DetalleSolicitudDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.SolicitudDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.HistoricoDAO>();

builder.Services.AddScoped<ProyectoExcel.Models.DAO.EmpresaValidaDAO>();

builder.Services.AddScoped<ProyectoExcel.Models.DAO.CurrentRequestStatusDAO>();
builder.Services.AddScoped<ProyectoExcel.Models.DAO.CodigoDePagoDAO>();



var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
