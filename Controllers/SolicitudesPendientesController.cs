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
        

        // NUEVOS DAOS inyectados
        private readonly CurrentRequestStatusDAO _estatusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;

        public SolicitudesPendientesController(
            SolicitudDAO solicitudDAO,
            Validador_solicitud validator,
            ExportarExcelService excelService,
            
            CurrentRequestStatusDAO estatusDAO,
            CodigoDePagoDAO codigoDePagoDAO)
        {
            _solicitudDAO = solicitudDAO;
            _validator = validator;
            _excelService = excelService;
            
            _estatusDAO = estatusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
        }

        public async Task<IActionResult> Index()
        {
            var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
            var viewModel = new SolicitudesPendientesViewModel();

            // Crear una lista de tareas de validación que se ejecutarán concurrentemente
            var validacionesTasks = solicitudes.Select(async s =>
            {
                var errores = await _validator.ValidarAsync(s);
                return new { Solicitud = s, Errores = errores };
            });

            // Esperar a que TODAS las validaciones terminen al mismo tiempo
            var resultados = await Task.WhenAll(validacionesTasks);

            // Procesar los resultados ya en memoria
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
                    viewModel.SolicitudesValidas.Add(resultado.Solicitud);
                }
            }

            return View(viewModel);
        }

        // GET: SolicitudesPendientes/Details/id
        public async Task<IActionResult> Details(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            return View(solicitud);
        }

        // GET: SolicitudesPendientes/Edit/id
        public async Task<IActionResult> Edit(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();


            // Obtener los datos reales desde la BD usando los nuevos DAOs
            var estadosDesdeBD = await _estatusDAO.ObtenerTodosAsync();
            var codigosDesdeBD = await _codigoDePagoDAO.ObtenerTodosAsync();

            // Pasarlos a la vista indicando (Lista, Value, Text, ValorSeleccionado)
            ViewBag.Estados = new SelectList(estadosDesdeBD, "IdCurrentRequestStatus", "Nombre", solicitud.IdCurrentRequestStatus);

            // Verificamos si detalles es nulo antes de buscar su ID para evitar excepciones
            var idCodigoActual = solicitud.detalles?.IdCodigoDePago;
            ViewBag.CodigosPago = new SelectList(codigosDesdeBD, "IdCodigoDePago", "Codigo", idCodigoActual);

            // Ejecutar validación y pasar warnings/errores a la vista
            var errores = await _validator.ValidarAsync(solicitud);
            ViewBag.Warnings = errores.Where(e => e.Severidad == "WARNING").ToList();
            ViewBag.Errores = errores.Where(e => e.Severidad == "ERROR").ToList();

            return View(solicitud);
        }

        // POST: SolicitudesPendientes/Edit/id
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Solicitud solicitud)
        {
            if (id != solicitud.IdSolicitud) return NotFound();

            try
            {
                await _solicitudDAO.ActualizarAsync(solicitud);
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Error al guardar: " + ex.Message);

                //  Si hay error y recargamos la vista, debemos volver a cargar las listas de la BD
                var estadosDesdeBD = await _estatusDAO.ObtenerTodosAsync();
                var codigosDesdeBD = await _codigoDePagoDAO.ObtenerTodosAsync();

                ViewBag.Estados = new SelectList(estadosDesdeBD, "IdCurrentRequestStatus", "Nombre", solicitud.IdCurrentRequestStatus);

                var idCodigoActual = solicitud.detalles?.IdCodigoDePago;
                ViewBag.CodigosPago = new SelectList(codigosDesdeBD, "IdCodigoDePago", "Codigo", idCodigoActual);

                return View(solicitud);
            }
        }

        //boton validar
        [HttpPost]
        public async Task<IActionResult> Validar(int id)
        {
            // Llamamos al DAO para actualizar la base de datos
            await _solicitudDAO.ValidarSolicitudAsync(id);

            // Recargamos la página 
            return RedirectToAction(nameof(Index));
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
        public async Task<IActionResult> DescargarValidas()
        {
            try
            {
                //obtenemos todas y vemos cuáles son válidas para sacar sus IDs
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

                // Generamos el Excel en memoria
                var stream = await _excelService.ExportarSolicitudesValidadasAsync();
                var fileName = $"Solicitudes_Validas_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                // eliminamos  las solicitudes que acabamos de exportar
                foreach (var id in idsValidas)
                {
                    await _solicitudDAO.EliminarSolicitudAsync(id);
                }

                // devolvemos el Excel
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
                // obtenemos todas y vemos cuáles tienen errores para sacar sus IDs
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

                // generamos el Excel en memoria
                var stream = await _excelService.ExportarSolicitudesConErroresAsync();
                var fileName = $"Solicitudes_ConErrores_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                // eliminamos de la base de datos las solicitudes que acabamos de exportar
                foreach (var id in idsConErrores)
                {
                    await _solicitudDAO.EliminarSolicitudAsync(id);
                }

                // devolvemos el Excel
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