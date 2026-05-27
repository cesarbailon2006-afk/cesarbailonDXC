using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;
using System;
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
