using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    [Autenticado]
    public class SolicitudesPendientesController : Controller
    {
        private readonly SolicitudDAO _solicitudDAO;
        private readonly Validador_solicitud _validator;
        private readonly ExportarExcelService _excelService;

        private readonly CurrentRequestStatusDAO _estatusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;
        private readonly SubtipoValidoDAO _subtipoDAO;

        public SolicitudesPendientesController(
            SolicitudDAO solicitudDAO,
            Validador_solicitud validator,
            ExportarExcelService excelService,
            CurrentRequestStatusDAO estatusDAO,
            CodigoDePagoDAO codigoDePagoDAO,
            SubtipoValidoDAO subtipoDAO) 
        {
            _solicitudDAO = solicitudDAO;
            _validator = validator;
            _excelService = excelService;
            _estatusDAO = estatusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
            _subtipoDAO = subtipoDAO;
        }

        public async Task<IActionResult> Index()
        {
            var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
            var viewModel = new SolicitudesPendientesViewModel();

            var validacionesTasks = solicitudes.Select(async s =>
            {
                var errores = await _validator.ValidarAsync(s);
                return new { Solicitud = s, Errores = errores };
            });

            var resultados = await Task.WhenAll(validacionesTasks);

            foreach (var resultado in resultados)
            {
                var tieneErrores = resultado.Errores.Any(e => e.Severidad == "ERROR");

                if (tieneErrores)
                {
                    viewModel.SolicitudesConErrores.Add(new SolicitudConErrores
                    {
                        Solicitud = resultado.Solicitud,
                        Errores = resultado.Errores
                    });
                }
                else
                {
                    viewModel.SolicitudesValidas.Add(new SolicitudConErrores
                    {
                        Solicitud = resultado.Solicitud,
                        Errores = resultado.Errores
                    });
                }
            }

            return View(viewModel);
        }

        public async Task<IActionResult> Details(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            return View(solicitud);
        }

        public async Task<IActionResult> Edit(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            var estadosDesdeBD = await _estatusDAO.ObtenerTodosAsync();
            var codigosDesdeBD = await _codigoDePagoDAO.ObtenerTodosAsync();
            var subtiposDesdeBD = await _subtipoDAO.ObtenerTodosAsync();

            ViewBag.Estados = new SelectList(estadosDesdeBD, "IdCurrentRequestStatus", "Nombre", solicitud.IdCurrentRequestStatus);
            ViewBag.Subtipos = new SelectList(subtiposDesdeBD, "IdSubtipo", "Codigo", solicitud.IdSubtipo); // NUEVO

            var idCodigoActual = solicitud.detalles?.IdCodigoDePago;
            ViewBag.CodigosPago = new SelectList(codigosDesdeBD, "IdCodigoDePago", "Codigo", idCodigoActual);

            var errores = await _validator.ValidarAsync(solicitud);
            ViewBag.Warnings = errores.Where(e => e.Severidad == "WARNING").ToList();
            ViewBag.Errores = errores.Where(e => e.Severidad == "ERROR").ToList();

            return View(solicitud);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Solicitud solicitud)
        {
            if (id != solicitud.IdSolicitud) return NotFound();

            // Parsear HoraInicio desde los campos del formulario en formato 12h (AM/PM)
            if (solicitud.detalles != null)
            {
                var horaStr = Request.Form["HoraInicioHora"].ToString();
                var minStr = Request.Form["HoraInicioMin"].ToString();
                var ampmStr = Request.Form["HoraInicioAmPm"].ToString();

                if (int.TryParse(horaStr, out int hora12) &&
                    int.TryParse(minStr, out int minuto) &&
                    !string.IsNullOrEmpty(ampmStr))
                {
                    int hora24 = hora12 == 12 ? 0 : hora12;
                    if (ampmStr.Equals("PM", StringComparison.OrdinalIgnoreCase)) hora24 += 12;
                    solicitud.detalles.HoraInicio = new TimeSpan(hora24, minuto, 0);
                }
                // Si no se puede parsear, dejamos HoraInicio como vino del binding (TimeSpan.Zero por defecto)
            }

            try
            {
                await _solicitudDAO.ActualizarAsync(solicitud);
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Error al guardar: " + ex.Message);

                var estadosDesdeBD = await _estatusDAO.ObtenerTodosAsync();
                var codigosDesdeBD = await _codigoDePagoDAO.ObtenerTodosAsync();
                var subtiposDesdeBD = await _subtipoDAO.ObtenerTodosAsync();

                ViewBag.Estados = new SelectList(estadosDesdeBD, "IdCurrentRequestStatus", "Nombre", solicitud.IdCurrentRequestStatus);
                ViewBag.Subtipos = new SelectList(subtiposDesdeBD, "IdSubtipo", "Codigo", solicitud.IdSubtipo);

                var idCodigoActual = solicitud.detalles?.IdCodigoDePago;
                ViewBag.CodigosPago = new SelectList(codigosDesdeBD, "IdCodigoDePago", "Codigo", idCodigoActual);

                return View(solicitud);
            }
        }

        [HttpPost]
        public async Task<IActionResult> Validar(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud?.CurrentRequestStatusObj?.Nombre?.Equals("SUBMITTED", StringComparison.OrdinalIgnoreCase) == true)
            {
                await _solicitudDAO.ActualizarEstadoAsync(id, "APPROVED");
            }
            await _solicitudDAO.ValidarSolicitudAsync(id);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Desvalidar(int id)
        {
            await _solicitudDAO.DesvalidarSolicitudAsync(id);
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> DescargarValidas()
        {
            try
            {
                var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
                var idsValidas = new List<int>();
                foreach (var s in solicitudes)
                {
                    var errores = await _validator.ValidarAsync(s);
                    if (!errores.Any(e => e.Severidad == "ERROR"))
                    {
                        idsValidas.Add(s.IdSolicitud);
                    }
                }

                var stream = await _excelService.ExportarSolicitudesValidadasAsync();
                var fileName = $"Solicitudes_Validas_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                foreach (var id in idsValidas)
                {
                    await _solicitudDAO.EliminarSolicitudAsync(id);
                }

                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpGet]
        public async Task<IActionResult> DescargarConErrores()
        {
            try
            {
                var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
                var idsConErrores = new List<int>();
                foreach (var s in solicitudes)
                {
                    var errores = await _validator.ValidarAsync(s);
                    if (errores.Any(e => e.Severidad == "ERROR"))
                    {
                        idsConErrores.Add(s.IdSolicitud);
                    }
                }

                var stream = await _excelService.ExportarSolicitudesConErroresAsync();
                var fileName = $"Solicitudes_ConErrores_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                foreach (var id in idsConErrores)
                {
                    await _solicitudDAO.EliminarSolicitudAsync(id);
                }
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error al generar el Excel: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }
    }
}