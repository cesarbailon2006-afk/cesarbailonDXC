using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Pantalla de historico de solicitudes ya validadas, con filtros
    /// avanzados (fechas, trabajador, empresa, manager, request subtype,
    /// rango de horas) y exportacion a Excel via <see cref="ExportarExcelService"/>.
    /// </summary>
    [Autenticado]
    public class HistoricoController : Controller
    {
        private readonly HistoricoDAO _historicoDAO;
        private readonly ExportarExcelService _excelService;
        private readonly SolicitudDAO _solicitudDAO;

        public HistoricoController(HistoricoDAO historicoDAO, ExportarExcelService excelService, SolicitudDAO solicitudDAO)
        {
            _historicoDAO = historicoDAO;
            _excelService = excelService;
            _solicitudDAO = solicitudDAO;
        }

        public async Task<IActionResult> Index(
            string fecha_desde, string fecha_hasta, string trabajador,
            string empresa, string manager, string request_subtype, // Cambiado a subtype
            string horas_minimas, string horas_maximas)
        {
            var historico = await _historicoDAO.ObtenerHistoricoFiltradoAsync(
                fecha_desde, fecha_hasta, trabajador, empresa, manager,
                request_subtype, horas_minimas, horas_maximas); // Pasa la variable al DAO

            ViewBag.FechaDesde = fecha_desde;
            ViewBag.FechaHasta = fecha_hasta;
            ViewBag.Trabajador = trabajador;
            ViewBag.Empresa = empresa;
            ViewBag.Manager = manager;
            ViewBag.RequestSubtype = request_subtype; // Cambiado a subtype
            ViewBag.HorasMinimas = horas_minimas;
            ViewBag.HorasMaximas = horas_maximas;

            return View(historico);
        }

        [HttpGet]
        public async Task<IActionResult> ExportarExcel(
            string fecha_desde, string fecha_hasta, string trabajador,
            string empresa, string manager, string request_subtype, // Cambiado a subtype
            string horas_minimas, string horas_maximas)
        {
            try
            {
                var historico = await _historicoDAO.ObtenerHistoricoFiltradoAsync(
                    fecha_desde, fecha_hasta, trabajador, empresa, manager,
                    request_subtype, horas_minimas, horas_maximas);

                var idsParaExportar = historico.Select(h => h.IdSolicitud).ToList();
                var stream = await _excelService.ExportarHistoricoExcelAsync(idsParaExportar);

                var fileName = $"Historico_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(stream,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        
        [HttpPost]
        public async Task<IActionResult> Desvalidar(int id, string returnUrl = null)
        {
            await _solicitudDAO.DesvalidarSolicitudAsync(id);

            
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        
        [HttpGet]
        public async Task<IActionResult> Details(int id, string returnUrl = null)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);

            if (solicitud == null)
            {
                return NotFound();
            }

            // Pasamos la URL a la vista usando ViewBag para que el botón "Volver" pueda usarla
            ViewBag.ReturnUrl = returnUrl;
            return View(solicitud);
        }
    }
}