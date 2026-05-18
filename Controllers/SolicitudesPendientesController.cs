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
    /// <summary>
    /// Pantalla central del manager: lista de solicitudes pendientes,
    /// validadas con el motor (<see cref="Validador_solicitud"/>) y separadas
    /// en dos pestanas (validas / con errores). Permite al manager revisar
    /// detalles, marcar como validada, ajustar codigos de pago y exportar
    /// el resultado a Excel.
    /// </summary>
    [Autenticado]
    public class SolicitudesPendientesController : Controller
    {
        private readonly SolicitudDAO _solicitudDAO;
        private readonly Validador_solicitud _validator;
        private readonly ExportarExcelService _excelService;

        private readonly CurrentRequestStatusDAO _estatusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;
        private readonly SubtipoValidoDAO _subtipoDAO;
        private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
        private readonly ManagerDAO _managerDAO;

        public SolicitudesPendientesController(
            SolicitudDAO solicitudDAO,
            Validador_solicitud validator,
            ExportarExcelService excelService,
            CurrentRequestStatusDAO estatusDAO,
            CodigoDePagoDAO codigoDePagoDAO,
            SubtipoValidoDAO subtipoDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ManagerDAO managerDAO)
        {
            _solicitudDAO = solicitudDAO;
            _validator = validator;
            _excelService = excelService;
            _estatusDAO = estatusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
            _subtipoDAO = subtipoDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _managerDAO = managerDAO;
        }

        /// <summary>
        /// Construye dos arreglos con los ids de subtipos y codigos de pago que
        /// NO requieren los campos AmountInHours / HoraInicio, para que la vista
        /// pueda deshabilitarlos dinamicamente al seleccionarlos.
        ///
        /// Subtipos: se consideran "bloqueados" los que pertenecen a una categoria
        /// con reglas AMOUNT_DEBE_SER_CERO o HORA_INICIO_NO_REQUERIDA en ReglasCategoria.
        /// Codigos de pago: heuristica por nombre (DISPON / ON CALL), consistente con
        /// ParsearCategoriaFallback del validador.
        /// </summary>
        private async Task CargarBloqueosHorasAsync(
            IEnumerable<SubtipoValido> subtipos,
            IEnumerable<CodigoDePago> codigosPago)
        {
            // 1) Subtipos bloqueados: aquellos cuya categoria tiene alguna de las dos reglas
            var tiposBloqueo = new[] { "AMOUNT_DEBE_SER_CERO", "HORA_INICIO_NO_REQUERIDA" };
            var categoriasBloqueo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var categoria in subtipos
                         .Select(s => s.Categoria)
                         .Where(c => !string.IsNullOrWhiteSpace(c))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var reglas = await _reglaCategoriaDAO.ObtenerReglasPorCategoriaAsync(categoria!);
                if (reglas.Any(r => tiposBloqueo.Contains(r.TipoValidacion, StringComparer.OrdinalIgnoreCase)))
                {
                    categoriasBloqueo.Add(categoria!);
                }
            }

            var subtiposBloqueoIds = subtipos
                .Where(s => !string.IsNullOrWhiteSpace(s.Categoria) && categoriasBloqueo.Contains(s.Categoria!))
                .Select(s => s.IdSubtipo)
                .ToArray();

            // 2) Codigos de pago bloqueados: heuristica por nombre
            var codigosBloqueoIds = codigosPago
                .Where(c => !string.IsNullOrWhiteSpace(c.Codigo) && EsCodigoDePagoSinHoras(c.Codigo))
                .Select(c => c.IdCodigoDePago)
                .ToArray();

            ViewBag.SubtiposSinHoras = subtiposBloqueoIds;
            ViewBag.CodigosPagoSinHoras = codigosBloqueoIds;
        }

        /// <summary>
        /// Codigos de pago asociados a disponibilidad/guardias, donde AmountInHours
        /// y HoraInicio no aplican. Detectado por tokens del codigo en mayusculas.
        /// </summary>
        private static bool EsCodigoDePagoSinHoras(string codigo)
        {
            var upper = codigo.ToUpperInvariant();
            return upper.Contains("DISPON")
                || upper.Contains("ON CALL")
                || upper.Contains("ONCALL");
        }

        public async Task<IActionResult> Index()
        {
            var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
            var viewModel = new SolicitudesPendientesViewModel
            {
                Managers = await _managerDAO.ObtenerTodosAsync()
            };

            //  Validar TODOS los comentarios de golpe
            var erroresIALote = await _validator.ValidarComentariosLoteAsync(solicitudes);

            var validacionesTasks = solicitudes.Select(async s =>
            {
                // Validaciones locales 
                var errores = await _validator.ValidarAsync(s);

                // Juntar con los errores de IA 
                if (erroresIALote.TryGetValue(s.IdSolicitud, out var erroresIA))
                {
                    errores.AddRange(erroresIA);
                }

                return new { Solicitud = s, Errores = errores };
            });

            var resultados = await Task.WhenAll(validacionesTasks);

            foreach (var resultado in resultados)
            {
                // FMT-022 (SUBMITTED → se aprueba al confirmar) no se considera
                // un bloqueante real: si es el unico error, la solicitud va a validas.
                var tieneErrores = resultado.Errores.Any(e => e.Codigo != "FMT-022");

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


        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            var estadosDesdeBD = await _estatusDAO.ObtenerTodosAsync();
            var codigosDesdeBD = await _codigoDePagoDAO.ObtenerTodosAsync();
            var subtiposDesdeBD = await _subtipoDAO.ObtenerTodosAsync();

            ViewBag.Estados = new SelectList(estadosDesdeBD, "IdCurrentRequestStatus", "Nombre", solicitud.IdCurrentRequestStatus);
            ViewBag.Subtipos = new SelectList(subtiposDesdeBD, "IdSubtipo", "Codigo", solicitud.IdSubtipo);

            var idCodigoActual = solicitud.detalles?.IdCodigoDePago;
            ViewBag.CodigosPago = new SelectList(codigosDesdeBD, "IdCodigoDePago", "Codigo", idCodigoActual);

            await CargarBloqueosHorasAsync(subtiposDesdeBD, codigosDesdeBD);

            // --- VALIDACIONES AL CARGAR LA PÁGINA ---

            // 1. Validación Local C# (Fechas, Horas)
            var errores = await _validator.ValidarAsync(solicitud);

            // 2. Validación IA (Individual y directa)
            var erroresIA = await _validator.ValidarComentarioIndividualAsync(solicitud);
            errores.AddRange(erroresIA);

            // 3. Pasarlos a la vista (usando ToUpper() por si hay diferencias de mayúsculas/minúsculas en BD)
            ViewBag.Warnings = errores.Where(e => e.Severidad?.Trim().ToUpper() == "WARNING").ToList();
            ViewBag.Errores = errores.Where(e => e.Severidad?.Trim().ToUpper() == "ERROR").ToList();

            return View(solicitud);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Solicitud solicitud)
        {
            if (id != solicitud.IdSolicitud) return NotFound();

            if (solicitud.detalles != null)
            {
                var horaStr = Request.Form["HoraInicioHora"].ToString();
                var minStr = Request.Form["HoraInicioMin"].ToString();
                var ampmStr = Request.Form["HoraInicioAmPm"].ToString();

                if (Request.Form["HoraInicioActiva"].ToString().Contains("true"))
                {
                    if (int.TryParse(horaStr, out int hora12) &&
                        int.TryParse(minStr, out int minuto) &&
                        !string.IsNullOrEmpty(ampmStr))
                    {
                        int hora24 = hora12 == 12 ? 0 : hora12;
                        if (ampmStr.Equals("PM", StringComparison.OrdinalIgnoreCase)) hora24 += 12;
                        solicitud.detalles.HoraInicio = new TimeSpan(hora24, minuto, 0);
                    }
                }
                else
                {
                    solicitud.detalles.HoraInicio = null;
                }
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

                await CargarBloqueosHorasAsync(subtiposDesdeBD, codigosDesdeBD);

                // --- RECARGAR VALIDACIONES SI HAY ERROR AL GUARDAR ---
                var errores = await _validator.ValidarAsync(solicitud);

                var erroresIA = await _validator.ValidarComentarioIndividualAsync(solicitud);
                errores.AddRange(erroresIA);

                ViewBag.Warnings = errores.Where(e => e.Severidad?.Trim().ToUpper() == "WARNING").ToList();
                ViewBag.Errores = errores.Where(e => e.Severidad?.Trim().ToUpper() == "ERROR").ToList();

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

                // 1. Validar TODOS los comentarios en lote usando la IA (Igual que en el Index)
                var erroresIALote = await _validator.ValidarComentariosLoteAsync(solicitudes);

                foreach (var s in solicitudes)
                {
                    // 2. Validaciones locales (Fechas, Formatos, etc.)
                    var errores = await _validator.ValidarAsync(s);

                    // 3. Juntar con los errores de comentarios de la IA
                    if (erroresIALote.TryGetValue(s.IdSolicitud, out var erroresIA))
                    {
                        errores.AddRange(erroresIA);
                    }

                    // Solo se considera valida si NO tiene NINGÚN error (ni local, ni de IA)
                    if (!errores.Any())
                    {
                        idsValidas.Add(s.IdSolicitud);
                    }
                }

                var stream = await _excelService.ExportarSolicitudesValidadasAsync(idsValidas);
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

                // 1. Validar TODOS los comentarios en lote usando la IA
                var erroresIALote = await _validator.ValidarComentariosLoteAsync(solicitudes);

                foreach (var s in solicitudes)
                {
                    // 2. Validaciones locales
                    var errores = await _validator.ValidarAsync(s);

                    // 3. Juntar con los errores de la IA
                    if (erroresIALote.TryGetValue(s.IdSolicitud, out var erroresIA))
                    {
                        errores.AddRange(erroresIA);
                    }

                    // Se incluye en "con errores" si hay CUALQUIER error (local o de IA)
                    if (errores.Any())
                    {
                        idsConErrores.Add(s.IdSolicitud);
                    }
                }

                // Pasamos la lista de IDs al servicio
                var stream = await _excelService.ExportarSolicitudesConErroresAsync(idsConErrores);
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

        [HttpPost]
        public async Task<IActionResult> ValidarTodas(List<int> ids)
        {
            if (ids != null && ids.Any())
            {
                foreach (var id in ids)
                {
                    var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);

                    // Lógica original de validación: si está en SUBMITTED, pasa a APPROVED
                    if (solicitud?.CurrentRequestStatusObj?.Nombre?.Equals("SUBMITTED", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        await _solicitudDAO.ActualizarEstadoAsync(id, "APPROVED");
                    }

                    // Validamos la solicitud individual
                    await _solicitudDAO.ValidarSolicitudAsync(id);
                }
            }

            // Recargamos la vista
            return RedirectToAction(nameof(Index));
        }
    }
}
