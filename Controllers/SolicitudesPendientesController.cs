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
        private readonly AsistenteValidacionService _asistente;

        public SolicitudesPendientesController(
            SolicitudDAO solicitudDAO,
            Validador_solicitud validator,
            ExportarExcelService excelService,
            CurrentRequestStatusDAO estatusDAO,
            CodigoDePagoDAO codigoDePagoDAO,
            SubtipoValidoDAO subtipoDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ManagerDAO managerDAO,
            AsistenteValidacionService asistente)
        {
            _solicitudDAO = solicitudDAO;
            _validator = validator;
            _excelService = excelService;
            _estatusDAO = estatusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
            _subtipoDAO = subtipoDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _managerDAO = managerDAO;
            _asistente = asistente;
        }

        /// <summary>
        /// Mapeo regla -> nombre del campo y como extraer el valor actual de la
        /// Solicitud. Decidimos por <see cref="ValidationError.Campo"/> (mas
        /// especifico), con fallback a <see cref="ValidationError.Tabla"/>
        /// para reglas antiguas. Razon: el catalogo de reglas mezcla tablas
        /// como "Solicitudes" o "DetalleSolicitud" cuando la regla en realidad
        /// valida un campo de subtipo o codigo de pago, y antes nos saltabamos
        /// la IA en esos casos (OBL-013 SUBTIPO_VALIDO, OBL-012 CodigoDePago).
        /// </summary>
        private static (string Campo, string ValorActual)? ExtraerValorParaSugerencia(
            ValidationError err, Solicitud s)
        {
            // 1) Routing por Campo (el nombre del campo del Excel/DTO).
            var porCampo = err.Campo switch
            {
                "ManagerName" => (Campo: "Manager", Valor: s.Manager?.ManagerName ?? string.Empty),
                "NombreEmpleado" => ("Empleado", s.Empleado?.NombreEmpleado ?? string.Empty),
                "RequestSubtype" => ("Subtipo", s.SubtipoObj?.Codigo ?? string.Empty),
                "CodigoDePago" => ("CodigoPago", s.detalles?.CodigoDePagoObj?.Codigo ?? string.Empty),
                _ => default
            };
            if (porCampo != default) return porCampo;

            // 2) Fallback por Tabla (compatible con reglas que solo distinguen
            //    por tabla y no por campo concreto).
            return err.Tabla switch
            {
                "Managers" => ("Manager",
                    s.Manager?.ManagerName ?? string.Empty),
                "Empleados" => ("Empleado",
                    s.Empleado?.NombreEmpleado ?? string.Empty),
                "SubtiposValidos" => ("Subtipo",
                    s.SubtipoObj?.Codigo ?? string.Empty),
                "CodigosDePago" => ("CodigoPago",
                    s.detalles?.CodigoDePagoObj?.Codigo ?? string.Empty),
                _ => null
            };
        }

        /// <summary>
        /// Enriquece los errores con sugerencias del Asistente IA. Se llama
        /// despues de validar: si el servicio esta caido la pagina sigue
        /// funcionando, los errores se muestran como hasta ahora (degradacion
        /// elegante via timeout corto en el HttpClient).
        /// </summary>
        private async Task EnriquecerConSugerenciasAsync(SolicitudConErrores sce)
        {
            foreach (var err in sce.Errores)
            {
                var datos = ExtraerValorParaSugerencia(err, sce.Solicitud);
                if (datos is null) continue;

                err.ValorActual = datos.Value.ValorActual;
                if (string.IsNullOrWhiteSpace(err.ValorActual)) continue;

                err.Sugerencia = await _asistente.ObtenerSugerenciaAsync(new SugerenciaRequest
                {
                    SolicitudId = sce.Solicitud.IdSolicitud,
                    Campo = datos.Value.Campo,
                    ValorActual = err.ValorActual,
                    ReglaViolada = err.Codigo,
                    ContextoFila = new Dictionary<string, string>
                    {
                        ["Manager"] = sce.Solicitud.Manager?.ManagerName ?? string.Empty,
                        ["Empleado"] = sce.Solicitud.Empleado?.NombreEmpleado ?? string.Empty,
                        ["Subtipo"] = sce.Solicitud.SubtipoObj?.Codigo ?? string.Empty,
                    },
                });
            }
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

            // Enriquecer cada error con la sugerencia del Asistente IA. Va en
            // paralelo y con timeout corto en el HttpClient; si el servicio
            // esta caido la pagina sigue funcionando (los errores se muestran
            // sin sugerencia, como antes).
            await Task.WhenAll(viewModel.SolicitudesConErrores
                .Select(EnriquecerConSugerenciasAsync));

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

            // 3. Enriquecer cada error con la sugerencia del Asistente IA (panel copiable).
            //    Reutilizamos la misma logica que en Index para mantener consistencia.
            var sceLocal = new SolicitudConErrores { Solicitud = solicitud, Errores = errores };
            await EnriquecerConSugerenciasAsync(sceLocal);

            // 4. Validacion secuencial: ordenamos por severidad (ERROR primero)
            //    y luego por codigo de regla. Solo se muestra el PRIMER error pendiente,
            //    los demas quedan ocultos hasta que el de arriba se valide.
            var todosErrores = errores
                .Where(e => e.Severidad?.Trim().ToUpper() == "ERROR")
                .OrderBy(e => e.Codigo ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var primerError = todosErrores.FirstOrDefault();

            ViewBag.Warnings = errores.Where(e => e.Severidad?.Trim().ToUpper() == "WARNING").ToList();
            // Solo enviamos a la vista el primer error a corregir; los demas se mostraran
            // en sucesivos guardados conforme se vayan resolviendo.
            ViewBag.Errores = primerError != null ? new List<ValidationError> { primerError } : new List<ValidationError>();
            ViewBag.ErroresPendientes = todosErrores.Count;
            ViewBag.ErrorActual = primerError;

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

                // Tras guardar, re-validamos. Solo redirigimos a Index cuando NO quedan
                // errores pendientes. Mientras queden, seguimos en Editar mostrando el
                // siguiente error a corregir ("hasta que no pasen del de arriba no se van").
                var solicitudActualizada = await _solicitudDAO.ObtenerPorIdAsync(id) ?? solicitud;
                var erroresPostGuardado = await _validator.ValidarAsync(solicitudActualizada);
                var erroresIAPost = await _validator.ValidarComentarioIndividualAsync(solicitudActualizada);
                erroresPostGuardado.AddRange(erroresIAPost);

                bool quedanErrores = erroresPostGuardado.Any(e =>
                    e.Severidad?.Trim().ToUpper() == "ERROR");

                if (!quedanErrores)
                {
                    // Todo limpio: volvemos al listado.
                    return RedirectToAction(nameof(Index));
                }

                // Quedan errores: re-cargamos la pagina con el siguiente pendiente.
                TempData["GuardadoOk"] = "Guardado correctamente. Aun queda algun error por corregir.";
                return RedirectToAction(nameof(Edit), new { id });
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

                // Tambien enriquecemos en la rama catch para que el panel IA siga visible.
                var sceCatch = new SolicitudConErrores { Solicitud = solicitud, Errores = errores };
                await EnriquecerConSugerenciasAsync(sceCatch);

                var primerErrorCatch = errores
                    .Where(e => e.Severidad?.Trim().ToUpper() == "ERROR")
                    .OrderBy(e => e.Codigo ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();

                ViewBag.Warnings = errores.Where(e => e.Severidad?.Trim().ToUpper() == "WARNING").ToList();
                ViewBag.Errores = primerErrorCatch != null ? new List<ValidationError> { primerErrorCatch } : new List<ValidationError>();
                ViewBag.ErrorActual = primerErrorCatch;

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

                // Persistir el Excel para que el Registro pueda re-descargarlo.
                await GuardarExportEnDiscoAsync(stream, fileName);

                // Un registro de auditoria por descarga (no por solicitud).
                int idRepresentativo = idsValidas.FirstOrDefault();
                string valoresJson =
                    $"{{\"archivo\":\"{fileName}\",\"total\":{idsValidas.Count}}}";
                await _solicitudDAO.RegistrarEnAuditoriaAsync(
                    idRepresentativo,
                    accion: "DESCARGAR_VALIDAS",
                    campo: null,
                    razon: $"Descarga de validas ({idsValidas.Count} solicitudes)",
                    valoresDespues: valoresJson);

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
        /// <summary>
        /// Copia el MemoryStream del Excel a un fichero en wwwroot/exports/
        /// para que el "Registro de Solicitudes" pueda servir la re-descarga.
        /// Devuelve la ruta relativa que se guarda en auditoria.
        /// </summary>
        private async Task<string> GuardarExportEnDiscoAsync(MemoryStream stream, string fileName)
        {
            var exportsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "exports");
            if (!Directory.Exists(exportsFolder))
            {
                Directory.CreateDirectory(exportsFolder);
            }

            var rutaCompleta = Path.Combine(exportsFolder, fileName);

            // Hacemos un Save sin agotar el stream para que el File() posterior
            // pueda devolverlo al navegador.
            stream.Position = 0;
            using (var fs = new FileStream(rutaCompleta, FileMode.Create))
            {
                await stream.CopyToAsync(fs);
            }
            stream.Position = 0;

            return $"exports/{fileName}";
        }

        /// <summary>
        /// Export ORIGINAL en formato Kronos (cabeceras en ingles, sin IA).
        /// Util para re-subir el Excel corregido al sistema upstream.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> DescargarConErrores()
        {
            return await DescargarErroneasInternoAsync(conIA: false);
        }

        /// <summary>
        /// Export NUEVO en español + columnas "Errores detectados" y
        /// "Que corregir" con la sugerencia del Asistente IA. Pensado para
        /// que el manager corrija a mano siguiendo las indicaciones.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> DescargarConErroresIA()
        {
            return await DescargarErroneasInternoAsync(conIA: true);
        }

        /// <summary>
        /// Ruta comun: detecta erroneas, opcionalmente las enriquece con IA
        /// y llama al exporter correspondiente. Asi evitamos duplicar la
        /// logica de validacion entre los dos endpoints.
        /// </summary>
        private async Task<IActionResult> DescargarErroneasInternoAsync(bool conIA)
        {
            try
            {
                var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
                var idsConErrores = new List<int>();
                var erroresPorSolicitud = new Dictionary<int, List<ValidationError>>();

                // 1. Validar TODOS los comentarios en lote usando la IA local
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

                    if (errores.Any())
                    {
                        idsConErrores.Add(s.IdSolicitud);

                        // 4. Solo enriquecemos si vamos al export IA: ahorra
                        //    llamadas al microservicio cuando el manager elige
                        //    el export Kronos para re-subir.
                        if (conIA)
                        {
                            var sce = new SolicitudConErrores
                            {
                                Solicitud = s,
                                Errores = errores
                            };
                            await EnriquecerConSugerenciasAsync(sce);
                            erroresPorSolicitud[s.IdSolicitud] = sce.Errores;
                        }
                    }
                }

                MemoryStream stream;
                string fileName;
                if (conIA)
                {
                    stream = await _excelService.ExportarSolicitudesConErroresIAAsync(
                        idsConErrores, erroresPorSolicitud);
                    fileName = $"Solicitudes_ConErrores_IA_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                }
                else
                {
                    stream = await _excelService.ExportarSolicitudesConErroresAsync(idsConErrores);
                    fileName = $"Solicitudes_ConErrores_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                }

                // 5. Persistir el Excel a disco para poder re-descargarlo desde el Registro.
                //    Se guarda en wwwroot/exports/<filename>.xlsx.
                var rutaArchivo = await GuardarExportEnDiscoAsync(stream, fileName);

                // 6. UN unico registro de auditoria por descarga (no por solicitud).
                //    En valoresDespues guardamos el nombre del archivo y el total de filas,
                //    para que el Registro pueda construir el boton de re-descarga.
                int idRepresentativo = idsConErrores.FirstOrDefault();
                string valoresJson =
                    $"{{\"archivo\":\"{fileName}\",\"total\":{idsConErrores.Count}}}";

                await _solicitudDAO.RegistrarEnAuditoriaAsync(
                    idRepresentativo,
                    accion: conIA ? "DESCARGAR_ERRONEAS_IA" : "DESCARGAR_ERRONEAS",
                    campo: null,
                    razon: $"Descarga {(conIA ? "en español con sugerencias IA" : "formato Kronos")} ({idsConErrores.Count} solicitudes)",
                    valoresDespues: valoresJson);

                // 7. Eliminar las solicitudes ya exportadas.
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

                    // Registro en auditoria para que aparezca en la pantalla
                    // "Registro de Solicitudes".
                    await _solicitudDAO.RegistrarEnAuditoriaAsync(
                        id, accion: "VALIDAR", campo: null,
                        razon: "Validacion masiva");
                }
            }

            // Recargamos la vista
            return RedirectToAction(nameof(Index));
        }
    }
}
