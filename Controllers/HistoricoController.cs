using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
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
            string empresa, string manager, string request_type,
            string horas_minimas, string horas_maximas)
        {
            // La BD hace todo el trabajo y devuelve solo lo filtrado
            var historico = await _historicoDAO.ObtenerHistoricoFiltradoAsync(
                fecha_desde, fecha_hasta, trabajador, empresa, manager,
                request_type, horas_minimas, horas_maximas);

            // Mantenemos los valores en la vista
            ViewBag.FechaDesde = fecha_desde;
            ViewBag.FechaHasta = fecha_hasta;
            ViewBag.Trabajador = trabajador;
            ViewBag.Empresa = empresa;
            ViewBag.Manager = manager;
            ViewBag.RequestType = request_type;
            ViewBag.HorasMinimas = horas_minimas;
            ViewBag.HorasMaximas = horas_maximas;

            return View(historico);
        }

        [HttpGet]
        public async Task<IActionResult> ExportarExcel(
            string fecha_desde, string fecha_hasta, string trabajador,
            string empresa, string manager, string request_type,
            string horas_minimas, string horas_maximas)
        {
            try
            {
                // Reutilizamos el DAO con la misma consulta filtrada
                var historico = await _historicoDAO.ObtenerHistoricoFiltradoAsync(
                    fecha_desde, fecha_hasta, trabajador, empresa, manager,
                    request_type, horas_minimas, horas_maximas);

                // Sacamos los IDs que han salido para la exportación completa
                var idsParaExportar = historico.Select(h => h.IdSolicitud).ToList();

                // Tu servicio genera el Excel completo con 30 campos para esos IDs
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
    
         //boton desvalidar
        [HttpPost]
        public async Task<IActionResult> Desvalidar(int id)
        {
            // Llamamos al DAO para actualizar la base de datos
            await _solicitudDAO.DesvalidarSolicitudAsync(id);
            // Recargamos la página 
            return RedirectToAction(nameof(Index));
        }

        

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);

            if (solicitud == null)
            {
                return NotFound();
            }

            return View(solicitud);
        }

    }
}