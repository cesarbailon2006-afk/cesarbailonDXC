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
            try
            {
                var horaStr = Request.Form["HoraInicioHora"].ToString();
                var minStr = Request.Form["HoraInicioMin"].ToString();
                var ampmStr = Request.Form["HoraInicioAmPm"].ToString();

                if (int.TryParse(horaStr, out int hora12) &&
                    int.TryParse(minStr, out int minuto) &&
                    !string.IsNullOrWhiteSpace(ampmStr))
                {
                    int hora24 = ampmStr.Equals("PM", StringComparison.OrdinalIgnoreCase)
                        ? (hora12 == 12 ? 12 : hora12 + 12)
                        : (hora12 == 12 ? 0 : hora12);

                    if (solicitud.detalles == null)
                        solicitud.detalles = new DetalleSolicitud { IdSolicitud = solicitud.IdSolicitud };

                    solicitud.detalles.HoraInicio = new TimeSpan(hora24, minuto, 0);
                }
            }
            catch
            {
                // Si no se puede parsear, dejamos HoraInicio como vino del binding (TimeSpan.Zero por defecto)
            }

            try
            {
                await _solicitudDAO.ActualizarAsync(solicitud);

                // Tras guardar, comprobar si la intervencion cruza la frontera DIA/NOCHE
                // y, en tal caso, dividirla creando una solicitud copia con la parte opuesta.
                await DividirSolicitudPorTurnoSiProcedeAsync(solicitud);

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

        // =====================================================================
        // SPLIT DIA/NOCHE
        // Si una intervencion empieza en horario diurno (06:00-22:00) y termina
        // en horario nocturno (22:00-06:00) o viceversa, se divide en dos
        // solicitudes: una que cubra el tramo DIA y otra el tramo NOCHE.
        // La original se actualiza con el primer tramo y se inserta una copia
        // con el segundo tramo.
        // =====================================================================
        private async Task DividirSolicitudPorTurnoSiProcedeAsync(Solicitud solicitud)
        {
            if (solicitud?.detalles == null) return;
            if (solicitud.detalles.AmountInHours <= 0) return;
            if (solicitud.detalles.HoraInicio == TimeSpan.Zero) return;
            if (solicitud.detalles.FechaInicio == null) return;

            // Recargar la solicitud completa para tener Subtipo (categoria, turno) actualizados
            var solCompleta = await _solicitudDAO.ObtenerPorIdAsync(solicitud.IdSolicitud);
            if (solCompleta == null) return;

            // Si ya tiene una hermana enlazada, ya fue dividida previamente: no re-dividir
            if (solCompleta.IdSolicitudHermana.HasValue) return;

            var subtipoActual = solCompleta.SubtipoObj == null
                ? null
                : await _subtipoDAO.ObtenerSubtipoAsync(solCompleta.SubtipoObj.Codigo ?? string.Empty);
            var categoria = subtipoActual?.Categoria;

            // Solo aplica a categorias que diferencian DIA/NOCHE
            if (string.IsNullOrEmpty(categoria)) return;
            var categoriasConTurno = new[] { "INTERVENCION", "SERV_TIME", "HORAS_EXTRA" };
            if (!categoriasConTurno.Contains(categoria, StringComparer.OrdinalIgnoreCase)) return;

            var horaInicio = solCompleta.detalles.HoraInicio;
            var totalHoras = solCompleta.detalles.AmountInHours;
            var fechaInicio = solCompleta.detalles.FechaInicio!.Value.Date;

            // Calcular split por minutos
            var segmentos = ComputarSegmentosDiaNoche(fechaInicio + horaInicio, totalHoras);
            if (segmentos.Count < 2) return; // No cruza frontera

            // Tomamos los primeros dos segmentos (caso comun: DIA->NOCHE o NOCHE->DIA)
            var primero = segmentos[0];
            var segundo = segmentos[1];

            // Subtipo objetivo del segundo segmento (turno opuesto al primero)
            var todosSubtipos = await _subtipoDAO.ObtenerTodosAsync();
            var subtipoOpuesto = BuscarSubtipoPorCategoriaYTurno(todosSubtipos, categoria!, segundo.Turno, subtipoActual);

            // Actualizar la original con el primer segmento
            solCompleta.detalles.HoraInicio = primero.Inicio.TimeOfDay;
            solCompleta.detalles.AmountInHours = primero.Horas;
            solCompleta.detalles.FechaInicio = primero.Inicio.Date;
            solCompleta.detalles.FechaFin = primero.Fin.Date;

            // Si el subtipo original NO coincide con el turno del primer segmento, intentar reasignarlo
            if (!string.Equals(subtipoActual?.Turno, primero.Turno, StringComparison.OrdinalIgnoreCase))
            {
                var subtipoPrimero = BuscarSubtipoPorCategoriaYTurno(todosSubtipos, categoria!, primero.Turno, subtipoActual);
                if (subtipoPrimero != null)
                {
                    solCompleta.IdSubtipo = subtipoPrimero.IdSubtipo;
                    solCompleta.SubtipoObj = subtipoPrimero;
                }
            }

            await _solicitudDAO.ActualizarAsync(solCompleta);

            // Crear copia para el segundo segmento
            var copia = new Solicitud
            {
                IdSolicitud = await _solicitudDAO.ObtenerSiguienteIdSolicitudAsync(),
                IdEmpleado = solCompleta.IdEmpleado,
                ManagerID = solCompleta.ManagerID,
                RequestType = solCompleta.RequestType,
                IdSubtipo = subtipoOpuesto?.IdSubtipo ?? solCompleta.IdSubtipo,
                SubtipoObj = subtipoOpuesto ?? solCompleta.SubtipoObj,
                DateCreated = solCompleta.DateCreated,
                DateFirstSubmitted = solCompleta.DateFirstSubmitted,
                DaysSinceFirstSubmission = solCompleta.DaysSinceFirstSubmission,
                IdCurrentRequestStatus = solCompleta.IdCurrentRequestStatus,
                CurrentRequestStatusObj = solCompleta.CurrentRequestStatusObj,
                CurrentRequestStatusDate = solCompleta.CurrentRequestStatusDate,
                CurrentRequestStatusDesc = solCompleta.CurrentRequestStatusDesc,
                Validada = false,
                detalles = new DetalleSolicitud
                {
                    IdSolicitud = 0, // se asigna al insertar
                    FechaInicio = segundo.Inicio.Date,
                    FechaFin = segundo.Fin.Date,
                    HoraInicio = segundo.Inicio.TimeOfDay,
                    IdCodigoDePago = solCompleta.detalles.IdCodigoDePago,
                    CodigoDePagoObj = solCompleta.detalles.CodigoDePagoObj,
                    AmountInHours = segundo.Horas,
                    SymbolicSourceType = solCompleta.detalles.SymbolicSourceType,
                    SymbolicAmountType = solCompleta.detalles.SymbolicAmountType,
                    UnavailableAmountHours = solCompleta.detalles.UnavailableAmountHours,
                    OverrideShift = solCompleta.detalles.OverrideShift,
                    CreateOpenShift = solCompleta.detalles.CreateOpenShift,
                    AutomaticApproval = solCompleta.detalles.AutomaticApproval,
                    CommentsNotes = solCompleta.detalles.CommentsNotes
                }
            };
            copia.detalles.IdSolicitud = copia.IdSolicitud;

            // Pre-enlazar la copia hacia la original (para que aparezca enlazada desde el inicio)
            copia.IdSolicitudHermana = solCompleta.IdSolicitud;

            await _solicitudDAO.InsertarCopiaAsync(copia);

            // Enlazar bidireccional: original <-> copia, asi en la UI ambas saben de la otra
            await _solicitudDAO.EnlazarHermanasAsync(solCompleta.IdSolicitud, copia.IdSolicitud);
        }

        /// <summary>
        /// Tramo de tiempo continuo dentro de un solo turno (DIA o NOCHE).
        /// </summary>
        private record SegmentoTurno(DateTime Inicio, DateTime Fin, string Turno, decimal Horas);

        /// <summary>
        /// Divide el rango [inicio, inicio+horas] en segmentos contiguos por turno.
        /// DIA = 06:00-22:00, NOCHE = 22:00-06:00 (cruza medianoche).
        /// </summary>
        private static List<SegmentoTurno> ComputarSegmentosDiaNoche(DateTime inicio, decimal horas)
        {
            var resultado = new List<SegmentoTurno>();
            if (horas <= 0) return resultado;

            var fin = inicio.AddMinutes((double)(horas * 60m));
            var cursor = inicio;

            while (cursor < fin)
            {
                bool esDia = EsHoraDia(cursor.TimeOfDay);
                var siguienteFrontera = ProximaFrontera(cursor, esDia);
                var segmentoFin = siguienteFrontera < fin ? siguienteFrontera : fin;
                decimal horasSegmento = (decimal)(segmentoFin - cursor).TotalHours;
                resultado.Add(new SegmentoTurno(cursor, segmentoFin, esDia ? "DIA" : "NOCHE", horasSegmento));
                cursor = segmentoFin;
            }

            return resultado;
        }

        /// <summary>
        /// True si la hora indicada cae en el rango diurno (06:00 inclusive a 22:00 exclusive).
        /// </summary>
        private static bool EsHoraDia(TimeSpan hora)
        {
            return hora >= TimeSpan.FromHours(6) && hora < TimeSpan.FromHours(22);
        }

        /// <summary>
        /// Devuelve el DateTime de la proxima frontera DIA/NOCHE despues de 'desde'.
        /// Si esDia=true, la siguiente frontera es 22:00 del dia actual.
        /// Si esDia=false, la siguiente frontera es 06:00 (hoy si todavia no ha pasado, sino mañana).
        /// </summary>
        private static DateTime ProximaFrontera(DateTime desde, bool esDia)
        {
            if (esDia)
            {
                return desde.Date.AddHours(22);
            }
            // Noche: si estamos antes de las 06:00 → 06:00 hoy. Si estamos despues de las 22:00 → 06:00 mañana.
            var seis = desde.Date.AddHours(6);
            if (desde < seis) return seis;
            return desde.Date.AddDays(1).AddHours(6);
        }

        /// <summary>
        /// Busca un subtipo de la misma categoria con el turno indicado.
        /// Si no encuentra coincidencia, devuelve null.
        /// </summary>
        private static SubtipoValido? BuscarSubtipoPorCategoriaYTurno(
            List<SubtipoValido> todos,
            string categoria,
            string turnoBuscado,
            SubtipoValido? referencia)
        {
            // Excluir el subtipo de referencia para forzar una coincidencia distinta.
            var candidatos = todos
                .Where(s => string.Equals(s.Categoria, categoria, StringComparison.OrdinalIgnoreCase))
                .Where(s => string.Equals(s.Turno, turnoBuscado, StringComparison.OrdinalIgnoreCase))
                .Where(s => referencia == null || s.IdSubtipo != referencia.IdSubtipo)
                .ToList();

            if (candidatos.Count == 0) return null;

            // Si la referencia tiene flags de festivo/fin de semana, intentar respetarlos
            if (referencia != null)
            {
                var match = candidatos.FirstOrDefault(s =>
                    s.EsFestivo == referencia.EsFestivo &&
                    s.EsFinDeSemana == referencia.EsFinDeSemana);
                if (match != null) return match;
            }

            return candidatos.First();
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
                var stream = await _excelService.ExportarSolicitudesValidadasAsync();
                var fileName = $"Solicitudes_Validas_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                await _solicitudDAO.EliminarPorValidadaAsync(true);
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
                var stream = await _excelService.ExportarSolicitudesConErroresAsync();
                var fileName = $"Solicitudes_ConErrores_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                await _solicitudDAO.EliminarPorValidadaAsync(false);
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