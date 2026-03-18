using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Services;

namespace ProyectoExcel.Controllers
{
    public class ExportarExcelController : Controller
    {
        private readonly MySqlReaderService _mySqlReaderService;

        public ExportarExcelController(MySqlReaderService mySqlReaderService)
        {
            _mySqlReaderService = mySqlReaderService;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> DescargarExcel()
        {
            try
            {
                var stream = await _mySqlReaderService.ExportarExcelAsync();
                var fileName = $"Solicitudes_Completas_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(stream, 
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        [HttpGet]
        public async Task<IActionResult> DescargarValidadas()
        {
            try
            {
                var stream = await _mySqlReaderService.ExportarSolicitudesValidadasAsync();
                var fileName = $"Solicitudes_Correctas_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(stream, 
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        [HttpGet]
        public async Task<IActionResult> DescargarConErrores()
        {
            try
            {
                var stream = await _mySqlReaderService.ExportarSolicitudesConErroresAsync();
                var fileName = $"Solicitudes_Errores_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(stream, 
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction("Index");
            }
        }
    }
}
