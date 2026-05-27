// Program.cs — PATCH
//
// Solo las lineas que hay que ANADIR al Program.cs ya existente del
// proyecto Project_DXC.

// using necesarios al inicio del fichero:
using ProyectoExcel.Services;     // <<< NUEVO

// ... resto del Program.cs sin cambios hasta llegar a la zona de servicios ...

// =====================================================================
// REGISTRO DE SERVICIOS — anadir estas dos lineas en el bloque donde
// se registran los demas (junto a builder.Services.AddControllersWithViews(), etc.)
// =====================================================================

// <<< NUEVO
builder.Services.AddMemoryCache();

builder.Services.AddHttpClient<IAsistenteValidacionService, AsistenteValidacionService>()
    .ConfigureHttpClient(c =>
    {
        // Timeout corto: si el asistente IA tarda, la pagina degrada con elegancia
        // y muestra el icono opaco de siempre. Mejor responder rapido sin sugerencia
        // que bloquear al manager.
        c.Timeout = TimeSpan.FromSeconds(5);
    });
// >>> FIN NUEVO

// ... resto sin cambios ...
