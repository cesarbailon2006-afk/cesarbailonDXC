using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers;

/// <summary>
/// Registro cronologico de acciones sobre solicitudes (validaciones,
/// descargas, ediciones, aplicaciones de sugerencia IA). Lee de la tabla
/// solicitudesauditoria. Es la pestaña de auditoria / compliance y, a
/// medio plazo, el dataset que alimenta la capa 3 del IA.
/// </summary>
[Autenticado]
public class RegistroController : Controller
{
    private readonly RegistroAuditoriaDAO _dao;

    public RegistroController(RegistroAuditoriaDAO dao)
    {
        _dao = dao;
    }

    /// <summary>
    /// Sirve un Excel persistido en wwwroot/exports/. Permite re-descargar
    /// desde el Registro las descargas pasadas (botón inline en cada fila
    /// con accion DESCARGAR_*).
    /// </summary>
    [HttpGet]
    public IActionResult DescargarArchivo(string archivo)
    {
        if (string.IsNullOrWhiteSpace(archivo)) return BadRequest("Falta el parametro archivo.");

        // Sanitizacion: solo permitir nombre, no rutas relativas.
        var safe = Path.GetFileName(archivo);
        if (safe != archivo) return BadRequest("Nombre invalido.");

        var ruta = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "exports", safe);
        if (!System.IO.File.Exists(ruta))
        {
            return NotFound($"No se ha encontrado {safe}. El archivo puede haber sido limpiado del servidor.");
        }

        var bytes = System.IO.File.ReadAllBytes(ruta);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            safe);
    }

    public async Task<IActionResult> Index(
        string? accion,
        string? manager,
        string? fecha_desde,
        string? fecha_hasta)
    {
        DateTime? desde = DateTime.TryParse(fecha_desde, out var d) ? d : null;
        DateTime? hasta = DateTime.TryParse(fecha_hasta, out var h) ? h : null;

        var registros = await _dao.ObtenerAsync(accion, manager, desde, hasta, limite: 500);

        // Resumen acumulado de los ultimos 7 dias para las tarjetas superiores.
        var resumen = await _dao.ObtenerResumenAsync(DateTime.Now.AddDays(-7));

        ViewBag.Accion = accion;
        ViewBag.Manager = manager;
        ViewBag.FechaDesde = fecha_desde;
        ViewBag.FechaHasta = fecha_hasta;
        ViewBag.Resumen = resumen;

        return View(registros);
    }
}
