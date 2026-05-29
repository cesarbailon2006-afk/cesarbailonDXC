using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization; // Asegúrate de tener este using para la manipulación de fechas

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Pantallas de estadisticas: KPIs por empleado, por empresa, vacaciones,
    /// arbol de clientes (empresa -> prefijo -> proyecto). Solo lectura,
    /// agregaciones via <see cref="EstadisticasDAO"/> y datos auxiliares de
    /// los DAOs de empresa / prefijo / proyecto / historico.
    /// </summary>
    [Autenticado]
    public class EstadisticasController : Controller
    {
        private const string SubtipoVacaciones = "ES ABSENCE REQUEST - SOLICITUD DE AUSENCIA";

        private readonly EmpleadoDAO _empleadoDAO;
        private readonly EstadisticasDAO _estadisticasDAO;
        private readonly EmpresaValidaDAO _empresaDAO;
        private readonly PrefijoEmpresaDAO _prefijoDAO;
        private readonly ProyectoClienteDAO _proyectoDAO;
        private readonly HistoricoDAO _historicoDAO;
        private readonly ManagerDAO _managerDAO;

        public EstadisticasController(
            EmpleadoDAO empleadoDAO,
            EstadisticasDAO estadisticasDAO,
            EmpresaValidaDAO empresaDAO,
            PrefijoEmpresaDAO prefijoDAO,
            ProyectoClienteDAO proyectoDAO,
            HistoricoDAO historicoDAO,
            ManagerDAO managerDAO)
        {
            _empleadoDAO = empleadoDAO;
            _estadisticasDAO = estadisticasDAO;
            _empresaDAO = empresaDAO;
            _prefijoDAO = prefijoDAO;
            _proyectoDAO = proyectoDAO;
            _historicoDAO = historicoDAO;
            _managerDAO = managerDAO;
        }

        public async Task<IActionResult> Index()
        {
            var empleados = await _empleadoDAO.ObtenerAprobados();
            var empleadosVacaciones = await _estadisticasDAO.ObtenerEmpleadosConVacacionesAsync(SubtipoVacaciones);
            var managersPorEmpleado = await _estadisticasDAO.ObtenerManagersPorEmpleadoAsync();
            var empresas = await _empresaDAO.ObtenerTodasAsync();
            var managers = await _managerDAO.ObtenerTodosAsync();
            ViewBag.Empresas = empresas;
            ViewBag.ArbolClientes = await ConstruirArbolAsync(empresas);
            return View(new EstadisticasIndexViewModel
            {
                Empleados = empleados,
                EmpleadosVacaciones = empleadosVacaciones,
                Managers = managers,
                ManagersPorEmpleado = managersPorEmpleado
            });
        }

        /// <summary>
        /// Construye el arbol Empresa -> Proyecto usando EmpresasValidas como
        /// fuente principal y ProyectosCliente.IdEmpresa como relacion directa.
        /// </summary>
        private async Task<ArbolClienteViewModel> ConstruirArbolAsync(List<string> empresasValidas)
        {
            var idsEmpresaPorNombre = await _empresaDAO.ObtenerIdsPorNombreAsync();
            var proyectos = await _proyectoDAO.ObtenerTodosAsync();
            var proyectosPorEmpresa = proyectos
                .Where(p => p.IdEmpresa.HasValue)
                .GroupBy(p => p.IdEmpresa!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.CodigoCompleto).ToList());

            var arbol = new ArbolClienteViewModel();
            foreach (var nombre in empresasValidas.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                var nodo = new EmpresaNodo
                {
                    IdEmpresa = idsEmpresaPorNombre.TryGetValue(nombre, out var idEmpresa) ? idEmpresa : null,
                    Nombre = nombre
                };

                if (nodo.IdEmpresa.HasValue &&
                    proyectosPorEmpresa.TryGetValue(nodo.IdEmpresa.Value, out var proyectosEmpresa))
                {
                    nodo.Proyectos = proyectosEmpresa;
                }
                arbol.Empresas.Add(nodo);
            }
            return arbol;
        }

        public async Task<IActionResult> Detalle(int id, DateTime? fechaDesde, DateTime? fechaHasta)
        {
            var empleado = await _empleadoDAO.ObtenerPorIdAsync(id);
            if (empleado == null) return NotFound();

            // LÓGICA DE MESES: Si no hay fecha, últimos 6 meses desde el día 1
            DateTime desde = fechaDesde ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-6);

            // LÓGICA DE MESES: Para el hasta, forzamos que sea el último día del mes a las 23:59:59
            DateTime hastaAux = fechaHasta ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            DateTime hasta = new DateTime(hastaAux.Year, hastaAux.Month,
                                         DateTime.DaysInMonth(hastaAux.Year, hastaAux.Month),
                                         23, 59, 59);

            var model = new EstadisticasViewModel
            {
                Empleado = empleado,
                FechaDesde = desde,
                FechaHasta = hasta
            };

            // 1. KPIs
            model.TotalGuardias = await _estadisticasDAO.ObtenerTotalPorCategoriaAsync(id, desde, hasta, "ON_CALL");
            model.TotalIntervenciones = await _estadisticasDAO.ObtenerTotalNoGuardiasAsync(id, desde, hasta);
            model.TotalHoras = await _estadisticasDAO.ObtenerTotalHorasAsync(id, desde, hasta);
            model.MediaIntervencionesPorGuardia = model.TotalGuardias > 0
                ? Math.Round((decimal)model.TotalIntervenciones / model.TotalGuardias, 2)
                : 0;

            // 2. Gráficas de barras mensuales
            model.GuardiasPorMes = await _estadisticasDAO.ObtenerEvolucionMensualAsync(id, desde, hasta, "ON_CALL");
            model.IntervencionesPorMes = await _estadisticasDAO.ObtenerEvolucionMensualNoGuardiasAsync(id, desde, hasta);

            // 3. Intervenciones por guardia (fecha)
            model.IntervencionesPorGuardia = await _estadisticasDAO.ObtenerIntervencionesPorGuardiaAsync(id, desde, hasta);

            // 4. Gráficas de Empresas — misma base que los KPIs
            var comentariosGuardia = await _estadisticasDAO.ObtenerComentariosPorCategoriaAsync(id, desde, hasta, "ON_CALL");
            var comentariosInterv = await _estadisticasDAO.ObtenerComentariosNoGuardiasAsync(id, desde, hasta);
            if (comentariosInterv.Any())
            {
                var empresas = await _empresaDAO.ObtenerEmpresasEnLoteAsync(comentariosInterv);
                model.IntervencionesPorEmpresa = empresas
                    .GroupBy(e => string.IsNullOrWhiteSpace(e) ? "Sin detectar" : e)
                    .ToDictionary(g => g.Key, g => g.Count());
            }

            if (comentariosGuardia.Any())
            {
                var empresas = await _empresaDAO.ObtenerEmpresasEnLoteAsync(comentariosGuardia);
                model.GuardiasPorEmpresa = empresas
                    .GroupBy(e => string.IsNullOrWhiteSpace(e) ? "Sin detectar" : e)
                    .ToDictionary(g => g.Key, g => g.Count());
            }

            // 5. Horas por empresa — usando TODAS las solicitudes validadas
            var comentariosConHoras = await _estadisticasDAO.ObtenerTodosComentariosConHorasAsync(id, desde, hasta);
            if (comentariosConHoras.Any())
            {
                var soloComentarios = comentariosConHoras.Select(c => c.Comentario).ToList();
                var empresasDetectadas = await _empresaDAO.ObtenerEmpresasEnLoteAsync(soloComentarios);

                var horasPorEmpresa = new Dictionary<string, decimal>();
                for (int i = 0; i < comentariosConHoras.Count; i++)
                {
                    var empresa = (i < empresasDetectadas.Count && !string.IsNullOrWhiteSpace(empresasDetectadas[i]))
                        ? empresasDetectadas[i] : "Sin detectar";
                    if (!horasPorEmpresa.ContainsKey(empresa))
                        horasPorEmpresa[empresa] = 0;
                    horasPorEmpresa[empresa] += comentariosConHoras[i].Horas;
                }
                model.HorasPorEmpresa = horasPorEmpresa;
            }

            // 6. Total empresas distintas (excluyendo "Sin detectar")
            var todasEmpresas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in model.IntervencionesPorEmpresa.Keys.Where(k => k != "Sin detectar")) todasEmpresas.Add(k);
            foreach (var k in model.GuardiasPorEmpresa.Keys.Where(k => k != "Sin detectar")) todasEmpresas.Add(k);
            foreach (var k in model.HorasPorEmpresa.Keys.Where(k => k != "Sin detectar")) todasEmpresas.Add(k);
            model.TotalEmpresas = todasEmpresas.Count;

            return View(model);
        }

        // =========================================================================
        // REGION: Estadísticas por Empresa
        // =========================================================================

        public async Task<IActionResult> DetalleEmpresa(string nombre, DateTime? fechaDesde, DateTime? fechaHasta)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return NotFound();

            // LÓGICA DE MESES
            DateTime desde = fechaDesde ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-6);
            DateTime hastaAux = fechaHasta ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            DateTime hasta = new DateTime(hastaAux.Year, hastaAux.Month,
                                         DateTime.DaysInMonth(hastaAux.Year, hastaAux.Month),
                                         23, 59, 59);

            var model = new EstadisticasEmpresaViewModel
            {
                NombreEmpresa = nombre,
                FechaDesde = desde,
                FechaHasta = hasta
            };

            // KPIs
            model.TotalGuardias = await _estadisticasDAO.ObtenerTotalPorEmpresaYCategoriaAsync(nombre, desde, hasta, "ON_CALL");
            model.TotalIntervenciones = await _estadisticasDAO.ObtenerTotalIntervencionesEmpresaAsync(nombre, desde, hasta);
            model.TotalHoras = await _estadisticasDAO.ObtenerTotalHorasEmpresaAsync(nombre, desde, hasta);
            model.MediaIntervencionesPorGuardia = model.TotalGuardias > 0
                ? Math.Round((decimal)model.TotalIntervenciones / model.TotalGuardias, 2)
                : 0;

            // Evolución mensual
            model.GuardiasPorMes = await _estadisticasDAO.ObtenerEvolucionMensualEmpresaAsync(nombre, desde, hasta, "ON_CALL");
            model.IntervencionesPorMes = await _estadisticasDAO.ObtenerEvolucionMensualIntervencionesEmpresaAsync(nombre, desde, hasta);

            // Trabajadores
            var trabajadores = await _estadisticasDAO.ObtenerTrabajadoresPorEmpresaAsync(nombre, desde, hasta);
            model.Trabajadores = trabajadores.Select(t => new TrabajadorEmpresaInfo
            {
                IdEmpleado = t.IdEmpleado,
                Nombre = t.Nombre,
                Guardias = t.Guardias,
                Intervenciones = t.Intervenciones,
                Horas = t.Horas
            }).ToList();
            model.TotalTrabajadores = model.Trabajadores.Count;

            return View(model);
        }

        public async Task<IActionResult> VacacionesEmpleado(int id, DateTime? fechaDesde, DateTime? fechaHasta)
        {
            var empleado = await _empleadoDAO.ObtenerPorIdAsync(id);
            if (empleado == null) return NotFound();

            DateTime? desde = fechaDesde.HasValue
                ? new DateTime(fechaDesde.Value.Year, fechaDesde.Value.Month, 1)
                : null;
            DateTime? hasta = null;
            if (fechaHasta.HasValue)
            {
                var hastaMes = new DateTime(fechaHasta.Value.Year, fechaHasta.Value.Month, 1);
                hasta = hastaMes.AddMonths(1).AddTicks(-1);
            }

            var solicitudes = await _estadisticasDAO.ObtenerVacacionesEmpleadoAsync(id, desde, hasta, SubtipoVacaciones);
            var managers = solicitudes
                .Select(s => s.Manager?.ManagerName ?? "")
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m)
                .ToList();

            return View(new VacacionesEmpleadoViewModel
            {
                Empleado = empleado,
                FechaDesde = desde,
                FechaHasta = hasta,
                Managers = managers,
                Solicitudes = solicitudes
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarCliente(string nombreCliente)
        {
            nombreCliente = nombreCliente?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(nombreCliente))
            {
                TempData["ErrorCliente"] = "El nombre del cliente no puede estar vacío.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            if (await _empresaDAO.ExisteAsync(nombreCliente))
            {
                TempData["ErrorCliente"] = $"El cliente \"{nombreCliente}\" ya existe en la lista.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            await _empresaDAO.InsertarAsync(nombreCliente);
            TempData["OkCliente"] = $"Cliente \"{nombreCliente}\" añadido correctamente.";
            return RedirectToAction("Index", new { tab = "empresas" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarCliente(string nombreCliente)
        {
            nombreCliente = nombreCliente?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(nombreCliente))
            {
                TempData["ErrorCliente"] = "No se pudo identificar el cliente a eliminar.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            if (!await _empresaDAO.ExisteAsync(nombreCliente))
            {
                TempData["ErrorCliente"] = $"El cliente \"{nombreCliente}\" no existe en la lista.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            await _empresaDAO.EliminarAsync(nombreCliente);
            TempData["OkCliente"] = $"Cliente \"{nombreCliente}\" eliminado correctamente.";
            return RedirectToAction("Index", new { tab = "empresas" });
        }

        // =========================================================================
        // REGION: Proyectos por Cliente (Phase 5 — plantilla CRUD sin cross-check)
        // =========================================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarProyecto(int? idEmpresa, string codigoCompleto, string? nombreProyecto)
        {
            codigoCompleto = codigoCompleto?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(codigoCompleto) || !idEmpresa.HasValue || idEmpresa.Value <= 0)
            {
                TempData["ErrorProyecto"] = "Faltan datos del proyecto (codigo o cliente).";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            if (!await _empresaDAO.ExisteIdAsync(idEmpresa.Value))
            {
                TempData["ErrorProyecto"] = "El cliente seleccionado no existe.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            if (await _proyectoDAO.ExisteCodigoAsync(codigoCompleto))
            {
                TempData["ErrorProyecto"] = $"El codigo \"{codigoCompleto}\" ya existe.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }

            try
            {
                await _proyectoDAO.InsertarAsync(codigoCompleto, null, idEmpresa, nombreProyecto);
                TempData["OkProyecto"] = $"Proyecto \"{codigoCompleto}\" anadido correctamente.";
            }
            catch (Exception ex)
            {
                TempData["ErrorProyecto"] = $"No se pudo anadir el proyecto: {ex.Message}";
            }
            return RedirectToAction("Index", new { tab = "empresas" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarNombreProyecto(int idProyecto, string? nombreProyecto)
        {
            if (idProyecto <= 0)
            {
                TempData["ErrorProyecto"] = "No se pudo identificar el proyecto.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }
            await _proyectoDAO.ActualizarNombreAsync(idProyecto, nombreProyecto);
            TempData["OkProyecto"] = "Nombre actualizado.";
            return RedirectToAction("Index", new { tab = "empresas" });
        }

        /// <summary>
        /// Toggle de Activo via AJAX. Devuelve JSON con el nuevo estado para que
        /// la UI actualice el switch sin recargar la pagina entera.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleProyectoActivo([FromForm] int idProyecto)
        {
            if (idProyecto <= 0) return BadRequest(new { ok = false, error = "id invalido" });
            try
            {
                var nuevo = await _proyectoDAO.ToggleActivoAsync(idProyecto);
                return Json(new { ok = true, activo = nuevo });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { ok = false, error = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarProyecto(int idProyecto)
        {
            if (idProyecto <= 0)
            {
                TempData["ErrorProyecto"] = "No se pudo identificar el proyecto.";
                return RedirectToAction("Index", new { tab = "empresas" });
            }
            await _proyectoDAO.EliminarAsync(idProyecto);
            TempData["OkProyecto"] = "Proyecto eliminado.";
            return RedirectToAction("Index", new { tab = "empresas" });
        }

        // =========================================================================
        // REGION: Prefijos por Cliente (gestion desde la pestana "Prefijos")
        // =========================================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarPrefijo(string empresa, string prefijo, string pais)
        {
            empresa = empresa?.Trim() ?? string.Empty;
            prefijo = prefijo?.Trim().ToUpperInvariant() ?? string.Empty;
            pais = string.IsNullOrWhiteSpace(pais) ? "ES" : pais.Trim().ToUpperInvariant();

            if (empresa.Length == 0 || prefijo.Length == 0)
            {
                TempData["ErrorPrefijo"] = "Faltan datos: necesito empresa y prefijo.";
                return RedirectToAction("Index", new { tab = "prefijos" });
            }

            if (await _prefijoDAO.ExistePrefijoPaisAsync(prefijo, pais))
            {
                TempData["ErrorPrefijo"] = $"El prefijo \"{prefijo}\" ya existe para pais {pais}.";
                return RedirectToAction("Index", new { tab = "prefijos" });
            }

            try
            {
                // Si el cliente no esta en EmpresasValidas lo damos de alta tambien,
                // para que aparezca en la tab "Por Cliente" como cabecera.
                if (!await _empresaDAO.ExisteAsync(empresa))
                {
                    await _empresaDAO.InsertarAsync(empresa);
                }
                await _prefijoDAO.InsertarAsync(prefijo, pais, empresa);
                TempData["OkPrefijo"] = $"Prefijo \"{prefijo}\" ({pais}) anadido a \"{empresa}\".";
            }
            catch (Exception ex)
            {
                TempData["ErrorPrefijo"] = $"No se pudo anadir el prefijo: {ex.Message}";
            }
            return RedirectToAction("Index", new { tab = "prefijos" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarPrefijo(int idPrefijo)
        {
            if (idPrefijo <= 0)
            {
                TempData["ErrorPrefijo"] = "No se pudo identificar el prefijo.";
                return RedirectToAction("Index", new { tab = "prefijos" });
            }
            try
            {
                await _prefijoDAO.EliminarAsync(idPrefijo);
                TempData["OkPrefijo"] = "Prefijo eliminado.";
            }
            catch (Exception ex)
            {
                // FK violation tipica: hay ProyectosCliente apuntando al prefijo.
                TempData["ErrorPrefijo"] = "No se pudo eliminar: probablemente hay proyectos asociados a este prefijo. Eliminalos antes en la pestana 'Por Cliente'.";
                Console.WriteLine($"[EliminarPrefijo] {ex.Message}");
            }
            return RedirectToAction("Index", new { tab = "prefijos" });
        }

        /// <summary>
        /// Auto-pueblar ProyectosCliente escaneando los CommentsNotes de
        /// solicitudes validadas y matcheando contra PrefijosEmpresa. No toca
        /// nada de validacion en tiempo de carga (cross-check sigue apagado);
        /// solo pre-llena el arbol de "Por Cliente" para no tener que dar de
        /// alta los codigos a mano.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportarProyectosDesdeHistorico()
        {
            try
            {
                var comentarios = await _historicoDAO.ObtenerComentariosValidadosDistintosAsync();
                if (comentarios.Count == 0)
                {
                    TempData["ErrorProyecto"] = "No hay comentarios en solicitudes validadas para escanear.";
                    return RedirectToAction("Index", new { tab = "empresas" });
                }

                var prefijos = await _prefijoDAO.ObtenerTodosAsync();
                if (prefijos.Count == 0)
                {
                    TempData["ErrorProyecto"] = "La tabla PrefijosEmpresa esta vacia. Ejecuta SQL\\CreatePrefijosEmpresa.sql primero.";
                    return RedirectToAction("Index", new { tab = "empresas" });
                }

                var idsEmpresaPorNombre = await _empresaDAO.ObtenerIdsPorNombreAsync();
                var resultado = await _proyectoDAO.ImportarDesdeHistoricoAsync(comentarios, prefijos, idsEmpresaPorNombre);

                var msg = $"Escaneados {comentarios.Count} comentarios. " +
                          $"{resultado.Importados} proyecto(s) importados, " +
                          $"{resultado.YaExisten} ya existian.";
                if (resultado.CodigosSinPrefijo.Count > 0)
                {
                    var muestra = string.Join(", ", resultado.CodigosSinPrefijo.Take(8));
                    var resto = resultado.CodigosSinPrefijo.Count > 8
                        ? $" (+{resultado.CodigosSinPrefijo.Count - 8} mas)" : "";
                    msg += $" {resultado.CodigosSinPrefijo.Count} codigos omitidos por prefijo no registrado: {muestra}{resto}.";
                }

                if (resultado.Importados > 0)
                    TempData["OkProyecto"] = msg;
                else
                    TempData["ErrorProyecto"] = msg;
            }
            catch (Exception ex)
            {
                TempData["ErrorProyecto"] = $"Fallo el import: {ex.Message}";
            }
            return RedirectToAction("Index", new { tab = "empresas" });
        }
    }
}
