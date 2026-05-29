using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Administracion CRUD de las reglas de validacion (generales, por categoria y de comentarios).
    /// Cada cambio se registra en ReglasAuditoria con ManagerID, JSON antes/despues y accion.
    /// </summary>
    [Autenticado]
    public class ReglasController : Controller
    {
        private const string TablaGeneral = "GENERAL";
        private const string TablaCategoria = "CATEGORIA";
        private const string TablaComentario = "COMENTARIO";

        private readonly ReglaValidacionDAO _reglaDAO;
        private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
        private readonly ReglaComentarioDAO _reglaComentarioDAO;
        private readonly ReglaAuditoriaDAO _auditoriaDAO;
        private readonly SubtipoValidoDAO _subtipoDAO;
        private readonly ILogger<ReglasController> _logger;

        private static readonly HashSet<string> SeveridadesValidas =
            new(ReglasAdminViewModel.SeveridadesDisponibles, StringComparer.OrdinalIgnoreCase);

        // Captura "-COPY" o "-COPY-N" al final del codigo. Se usa para incrementar
        // el contador en duplicaciones sucesivas en lugar de concatenar "2".
        private static readonly Regex SufijoCopiaRegex =
            new(@"-COPY(?:-(\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public ReglasController(
            ReglaValidacionDAO reglaDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ReglaComentarioDAO reglaComentarioDAO,
            ReglaAuditoriaDAO auditoriaDAO,
            SubtipoValidoDAO subtipoDAO,
            ILogger<ReglasController> logger)
        {
            _reglaDAO = reglaDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _reglaComentarioDAO = reglaComentarioDAO;
            _auditoriaDAO = auditoriaDAO;
            _subtipoDAO = subtipoDAO;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new ReglasAdminViewModel
            {
                Generales = await _reglaDAO.ObtenerTodasAsync(),
                Categoria = await _reglaCategoriaDAO.ObtenerTodasAsync(),
                Comentarios = await _reglaComentarioDAO.ObtenerTodasAsync(),
                Auditoria = await _auditoriaDAO.ObtenerRecientesAsync(50),
                SubtiposPorCategoria = await CargarSubtiposPorCategoriaAsync()
            };

            return View(vm);
        }

        /// <summary>
        /// Construye el mapa Categoria -> lista de subtipos para el preview
        /// del wizard de creacion de reglas por categoria. Se basa en
        /// SubtiposValidos (cacheado 10 min en su DAO), agrupado por la
        /// columna Categoria. Subtipos sin categoria se omiten.
        /// </summary>
        private async Task<Dictionary<string, List<SubtipoValido>>> CargarSubtiposPorCategoriaAsync()
        {
            var todos = await _subtipoDAO.ObtenerTodosAsync();
            return todos
                .Where(s => !string.IsNullOrWhiteSpace(s.Categoria))
                .GroupBy(s => s.Categoria!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderBy(s => s.Codigo, StringComparer.OrdinalIgnoreCase).ToList(),
                    StringComparer.OrdinalIgnoreCase);
        }

        // =========================================================
        // REGLAS GENERALES
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleGeneral(int id, bool activa)
        {
            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var ok = await _reglaDAO.ActualizarActivaAsync(id, activa);
            if (ok)
            {
                regla.Activa = activa;
                await Auditar(TablaGeneral, id, regla.Codigo, "TOGGLE", antes, Serializar(regla));
            }
            return Resultado(ok,
                activa ? $"Regla #{id} activada." : $"Regla #{id} desactivada.",
                $"No se pudo actualizar la regla #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeveridadGeneral(int id, string severidad)
        {
            if (!SeveridadesValidas.Contains(severidad ?? string.Empty))
                return Resultado(false, "", "Severidad no valida.");

            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var nuevaSeveridad = severidad!.ToUpperInvariant();
            var ok = await _reglaDAO.ActualizarSeveridadAsync(id, nuevaSeveridad);
            if (ok)
            {
                regla.Severidad = nuevaSeveridad;
                await Auditar(TablaGeneral, id, regla.Codigo, "SEVERIDAD", antes, Serializar(regla));
            }
            return Resultado(ok,
                $"Severidad de regla #{id} cambiada a {nuevaSeveridad}.",
                $"No se pudo actualizar la severidad de la regla #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParametrosGeneral(int id, string? parametro1, string? parametro2, string? descripcion)
        {
            var errorDesc = ValidarDescripcion(descripcion);
            if (errorDesc != null) return Resultado(false, "", errorDesc);

            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            var antes = Serializar(regla);

            // Detectar que cambio: parametros y/o descripcion. Permite usar el
            // mismo modal para reglas con o sin parametros (en este ultimo caso
            // solo se actualiza la descripcion).
            var (p1, p2) = info.UsaAlgunParametro
                ? TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2)
                : (regla.Parametro1, regla.Parametro2);

            var paramsCambiaron = info.UsaAlgunParametro &&
                (!string.Equals(regla.Parametro1 ?? string.Empty, p1 ?? string.Empty, StringComparison.Ordinal)
              || !string.Equals(regla.Parametro2 ?? string.Empty, p2 ?? string.Empty, StringComparison.Ordinal));

            var nuevaDesc = descripcion!.Trim();
            var descCambio = !string.Equals(regla.Descripcion?.Trim() ?? string.Empty, nuevaDesc, StringComparison.Ordinal);

            if (!paramsCambiaron && !descCambio)
                return Resultado(true, $"Regla #{id} sin cambios.", "");

            var paramsOk = true;
            if (paramsCambiaron)
            {
                paramsOk = await _reglaDAO.ActualizarParametrosAsync(id, p1, p2);
                if (paramsOk)
                {
                    regla.Parametro1 = p1;
                    regla.Parametro2 = p2;
                }
            }

            var descOk = true;
            if (descCambio && paramsOk)
            {
                descOk = await _reglaDAO.ActualizarDescripcionAsync(id, nuevaDesc);
                if (descOk) regla.Descripcion = nuevaDesc;
            }

            var ok = paramsOk && descOk;
            var display = TipoReglaMetadata.FormatearParametros(info, regla.Parametro1, regla.Parametro2);

            if (ok)
            {
                var accion = (paramsCambiaron, descCambio) switch
                {
                    (true, true) => "PARAMETROS+DESCRIPCION",
                    (true, false) => "PARAMETROS",
                    (false, true) => "DESCRIPCION",
                    _ => "EDIT"
                };
                await Auditar(TablaGeneral, id, regla.Codigo, accion, antes, Serializar(regla));
            }

            return ResultadoConDisplay(ok,
                $"Regla #{id} actualizada.",
                $"No se pudo actualizar la regla #{id}.",
                display);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearGeneral(ReglaValidacion regla)
        {
            // Tipo y severidad siguen siendo obligatorios; el codigo es opcional
            // y, si va vacio, lo auto-generamos como OBL-NNN o FMT-NNN segun el
            // tipo (NNN = max existente con ese prefijo + 1).
            if (string.IsNullOrWhiteSpace(regla.TipoValidacion))
                return Resultado(false, "", "El tipo de validacion es obligatorio.");
            if (!SeveridadesValidas.Contains(regla.Severidad ?? string.Empty))
                return Resultado(false, "", "Severidad no valida.");

            if (string.IsNullOrWhiteSpace(regla.Codigo))
            {
                var prefijo = TipoReglaMetadata.PrefijoCodigoGeneral(regla.TipoValidacion);
                var existentes = (await _reglaDAO.ObtenerTodasAsync()).Select(r => (string?)r.Codigo);
                regla.Codigo = TipoReglaMetadata.SugerirSiguienteCodigo(prefijo, existentes);
            }

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, regla.Parametro1, regla.Parametro2);
            regla.Parametro1 = p1;
            regla.Parametro2 = p2;
            regla.Severidad = regla.Severidad.ToUpperInvariant();

            var idNuevo = await _reglaDAO.CrearAsync(regla);
            if (idNuevo > 0)
            {
                regla.IdRegla = idNuevo;
                await Auditar(TablaGeneral, idNuevo, regla.Codigo, "CREAR", null, Serializar(regla));
                return Resultado(true, $"Regla general creada con id #{idNuevo}.", "");
            }
            return Resultado(false, "", "No se pudo crear la regla.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarGeneral(int id)
        {
            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaGeneral, null, regla.Codigo, "ELIMINAR", antes, null);
                return Resultado(true, $"Regla #{id} eliminada.", "");
            }
            return Resultado(false, "", $"No se pudo eliminar la regla #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DuplicarGeneral(int id)
        {
            var original = await _reglaDAO.ObtenerPorIdAsync(id);
            if (original == null) return Resultado(false, "", $"No existe la regla #{id}.");

            var todas = await _reglaDAO.ObtenerTodasAsync();
            var existentes = todas.Select(r => r.Codigo).Where(c => !string.IsNullOrEmpty(c)).Cast<string>();

            var copia = new ReglaValidacion
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo, existentes),
                Campo = original.Campo,
                Tabla = original.Tabla,
                Severidad = original.Severidad,
                Descripcion = original.Descripcion, // Ya no pone [Copia]
                TipoValidacion = original.TipoValidacion,
                CampoRuta = original.CampoRuta,
                Parametro1 = original.Parametro1,
                Parametro2 = original.Parametro2,
                Activa = false, // Se crea desactivada por precaución
                Orden = 0
            };

            var idNuevo = await _reglaDAO.CrearAsync(copia);
            if (idNuevo > 0)
            {
                copia.IdRegla = idNuevo;
                await Auditar(TablaGeneral, idNuevo, copia.Codigo, "DUPLICAR", Serializar(original), Serializar(copia));
                return Resultado(true, $"Regla duplicada como #{idNuevo} (desactivada).", "");
            }
            return Resultado(false, "", "No se pudo duplicar la regla.");
        }



        // =========================================================
        // REGLAS DE CATEGORIA
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCategoria(int id, bool activa, string categoria)
        {
            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var ok = await _reglaCategoriaDAO.ActualizarActivaAsync(id, activa, categoria ?? string.Empty);
            if (ok)
            {
                regla.Activa = activa;
                await Auditar(TablaCategoria, id, regla.Codigo, "TOGGLE", antes, Serializar(regla));
            }
            return Resultado(ok,
                activa ? $"Regla de categoria #{id} activada." : $"Regla de categoria #{id} desactivada.",
                $"No se pudo actualizar la regla de categoria #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeveridadCategoria(int id, string severidad, string categoria)
        {
            if (!SeveridadesValidas.Contains(severidad ?? string.Empty))
                return Resultado(false, "", "Severidad no valida.");

            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var nuevaSeveridad = severidad!.ToUpperInvariant();
            var ok = await _reglaCategoriaDAO.ActualizarSeveridadAsync(id, nuevaSeveridad, categoria ?? string.Empty);
            if (ok)
            {
                regla.Severidad = nuevaSeveridad;
                await Auditar(TablaCategoria, id, regla.Codigo, "SEVERIDAD", antes, Serializar(regla));
            }
            return Resultado(ok,
                $"Severidad de regla de categoria #{id} cambiada a {nuevaSeveridad}.",
                $"No se pudo actualizar la severidad de la regla de categoria #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParametrosCategoria(int id, string? parametro1, string? parametro2, string categoria, string? descripcion)
        {
            var errorDesc = ValidarDescripcion(descripcion);
            if (errorDesc != null) return Resultado(false, "", errorDesc);

            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            var antes = Serializar(regla);

            var (p1, p2) = info.UsaAlgunParametro
                ? TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2)
                : (regla.Parametro1, regla.Parametro2);

            var paramsCambiaron = info.UsaAlgunParametro &&
                (!string.Equals(regla.Parametro1 ?? string.Empty, p1 ?? string.Empty, StringComparison.Ordinal)
              || !string.Equals(regla.Parametro2 ?? string.Empty, p2 ?? string.Empty, StringComparison.Ordinal));

            var nuevaDesc = descripcion!.Trim();
            var descCambio = !string.Equals(regla.Descripcion?.Trim() ?? string.Empty, nuevaDesc, StringComparison.Ordinal);

            if (!paramsCambiaron && !descCambio)
                return Resultado(true, $"Regla de categoria #{id} sin cambios.", "");

            var paramsOk = true;
            if (paramsCambiaron)
            {
                paramsOk = await _reglaCategoriaDAO.ActualizarParametrosAsync(id, p1, p2, categoria ?? string.Empty);
                if (paramsOk)
                {
                    regla.Parametro1 = p1;
                    regla.Parametro2 = p2;
                }
            }

            var descOk = true;
            if (descCambio && paramsOk)
            {
                descOk = await _reglaCategoriaDAO.ActualizarDescripcionAsync(id, nuevaDesc, categoria ?? string.Empty);
                if (descOk) regla.Descripcion = nuevaDesc;
            }

            var ok = paramsOk && descOk;
            var display = TipoReglaMetadata.FormatearParametros(info, regla.Parametro1, regla.Parametro2);

            if (ok)
            {
                var accion = (paramsCambiaron, descCambio) switch
                {
                    (true, true) => "PARAMETROS+DESCRIPCION",
                    (true, false) => "PARAMETROS",
                    (false, true) => "DESCRIPCION",
                    _ => "EDIT"
                };
                await Auditar(TablaCategoria, id, regla.Codigo, accion, antes, Serializar(regla));
            }

            return ResultadoConDisplay(ok,
                $"Regla de categoria #{id} actualizada.",
                $"No se pudo actualizar la regla de categoria #{id}.",
                display);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearCategoria(ReglaCategoria regla)
        {
            // Tipo, severidad y categoria siguen siendo obligatorios; el codigo
            // es opcional y, si va vacio, se auto-genera como CAT-NNN.
            if (string.IsNullOrWhiteSpace(regla.TipoValidacion))
                return Resultado(false, "", "El tipo de validacion es obligatorio.");
            if (!SeveridadesValidas.Contains(regla.Severidad ?? string.Empty))
                return Resultado(false, "", "Severidad no valida.");
            if (string.IsNullOrWhiteSpace(regla.Categoria))
                return Resultado(false, "", "La categoria es obligatoria.");

            if (string.IsNullOrWhiteSpace(regla.Codigo))
            {
                var existentes = (await _reglaCategoriaDAO.ObtenerTodasAsync()).Select(r => (string?)r.Codigo);
                regla.Codigo = TipoReglaMetadata.SugerirSiguienteCodigo(
                    TipoReglaMetadata.PrefijoCodigoCategoria, existentes);
            }

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, regla.Parametro1, regla.Parametro2);
            regla.Parametro1 = p1;
            regla.Parametro2 = p2;
            regla.Severidad = regla.Severidad.ToUpperInvariant();
            if (regla.AplicaATurno == "") regla.AplicaATurno = null;

            var idNuevo = await _reglaCategoriaDAO.CrearAsync(regla);
            if (idNuevo > 0)
            {
                regla.IdReglaCategoria = idNuevo;
                await Auditar(TablaCategoria, idNuevo, regla.Codigo, "CREAR", null, Serializar(regla));
                return Resultado(true, $"Regla de categoría creada con id #{idNuevo}.", "");
            }
            return Resultado(false, "", "No se pudo crear la regla.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarCategoria(int id)
        {
            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaCategoriaDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaCategoria, null, regla.Codigo, "ELIMINAR", antes, null);
                return Resultado(true, $"Regla de categoria #{id} eliminada.", "");
            }
            return Resultado(false, "", $"No se pudo eliminar la regla de categoria #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DuplicarCategoria(int id)
        {
            var original = await _reglaCategoriaDAO.ObtenerPorIdAsync(id);
            if (original == null) return Resultado(false, "", $"No existe la regla de categoria #{id}.");

            var todas = await _reglaCategoriaDAO.ObtenerTodasAsync();
            var existentes = todas.Select(r => r.Codigo).Where(c => !string.IsNullOrEmpty(c)).Cast<string>();

            var copia = new ReglaCategoria
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo, existentes),
                Categoria = original.Categoria,
                TipoValidacion = original.TipoValidacion,
                Severidad = original.Severidad,
                Descripcion = original.Descripcion, // Ya no pone [Copia]
                Parametro1 = original.Parametro1,
                Parametro2 = original.Parametro2,
                AplicaATurno = original.AplicaATurno,
                Activa = false,
                Orden = 0
            };

            var idNuevo = await _reglaCategoriaDAO.CrearAsync(copia);
            if (idNuevo > 0)
            {
                copia.IdReglaCategoria = idNuevo;
                await Auditar(TablaCategoria, idNuevo, copia.Codigo, "DUPLICAR", Serializar(original), Serializar(copia));
                return Resultado(true, $"Regla duplicada como #{idNuevo} (desactivada).", "");
            }
            return Resultado(false, "", "No se pudo duplicar la regla.");
        }



        // =========================================================
        // REGLAS DE COMENTARIOS
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleComentario(int id, bool activa)
        {
            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var ok = await _reglaComentarioDAO.ActualizarActivaAsync(id, activa);
            if (ok)
            {
                regla.Activa = activa;
                await Auditar(TablaComentario, id, regla.Codigo, "TOGGLE", antes, Serializar(regla));
            }
            return Resultado(ok,
                activa ? $"Regla de comentario #{id} activada." : $"Regla de comentario #{id} desactivada.",
                $"No se pudo actualizar la regla de comentario #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeveridadComentario(int id, string severidad)
        {
            if (!SeveridadesValidas.Contains(severidad ?? string.Empty))
                return Resultado(false, "", "Severidad no valida.");

            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var nuevaSeveridad = severidad!.ToUpperInvariant();
            var ok = await _reglaComentarioDAO.ActualizarSeveridadAsync(id, nuevaSeveridad);
            if (ok)
            {
                regla.Severidad = nuevaSeveridad;
                await Auditar(TablaComentario, id, regla.Codigo, "SEVERIDAD", antes, Serializar(regla));
            }
            return Resultado(ok,
                $"Severidad de regla de comentario #{id} cambiada a {nuevaSeveridad}.",
                $"No se pudo actualizar la severidad de la regla de comentario #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParametrosComentario(int id, string? parametro1, string? parametro2, string? descripcion, string? categoria)
        {
            var errorDesc = ValidarDescripcion(descripcion);
            if (errorDesc != null) return Resultado(false, "", errorDesc);

            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoComentario(regla.TipoValidacion);
            var antes = Serializar(regla);

            var (p1, p2) = info.UsaAlgunParametro
                ? TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2)
                : (regla.Parametro1, regla.Parametro2);

            var paramsCambiaron = info.UsaAlgunParametro &&
                (!string.Equals(regla.Parametro1 ?? string.Empty, p1 ?? string.Empty, StringComparison.Ordinal)
              || !string.Equals(regla.Parametro2 ?? string.Empty, p2 ?? string.Empty, StringComparison.Ordinal));

            var nuevaDesc = descripcion!.Trim();
            var descCambio = !string.Equals(regla.Descripcion?.Trim() ?? string.Empty, nuevaDesc, StringComparison.Ordinal);

            // Detectar si la categoría cambió
            var catCambio = !string.Equals(regla.categoria ?? string.Empty, categoria ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            if (!paramsCambiaron && !descCambio && !catCambio)
                return Resultado(true, $"Regla #{id} sin cambios.", "");

            var paramsOk = true;
            if (paramsCambiaron || catCambio)
            {
                // Llamada al DAO con el nuevo parámetro de categoría
                paramsOk = await _reglaComentarioDAO.ActualizarParametrosAsync(id, p1, p2, categoria);
                if (paramsOk)
                {
                    regla.Parametro1 = p1;
                    regla.Parametro2 = p2;
                    regla.categoria = categoria;
                }
            }

            var descOk = true;
            if (descCambio && paramsOk)
            {
                descOk = await _reglaComentarioDAO.ActualizarDescripcionAsync(id, nuevaDesc);
                if (descOk) regla.Descripcion = nuevaDesc;
            }

            var ok = paramsOk && descOk;
            var display = TipoReglaMetadata.FormatearParametros(info, regla.Parametro1, regla.Parametro2);

            if (ok)
            {
                await Auditar(TablaComentario, id, regla.Codigo, "EDIT_PARAMS_CAT", antes, Serializar(regla));
            }

            return ResultadoConDisplay(ok,
                $"Regla #{id} actualizada.",
                $"No se pudo actualizar la regla #{id}.",
                display);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearComentario(ReglaComentario regla)
        {
            // Nota: Aquí se usa el Model Binding de ASP.NET, si la clase ReglaComentario 
            // tiene la propiedad Categoria, se llenará sola desde el Wizard.
            if (string.IsNullOrWhiteSpace(regla.TipoValidacion)) return Resultado(false, "", "Tipo obligatorio.");
            if (!SeveridadesValidas.Contains(regla.Severidad ?? "")) return Resultado(false, "", "Severidad no válida.");

            var info = TipoReglaMetadata.InfoComentario(regla.TipoValidacion);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, regla.Parametro1, regla.Parametro2);
            regla.Parametro1 = p1;
            regla.Parametro2 = p2;
            regla.Severidad = regla.Severidad.ToUpperInvariant();

            var idNuevo = await _reglaComentarioDAO.CrearAsync(regla);
            if (idNuevo > 0)
            {
                regla.IdReglaComentario = idNuevo;
                await Auditar(TablaComentario, idNuevo, regla.Codigo, "CREAR", null, Serializar(regla));
                return Resultado(true, $"Regla creada con id #{idNuevo}.", "");
            }
            return Resultado(false, "", "No se pudo crear.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarComentario(int id)
        {
            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaComentarioDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaComentario, null, regla.Codigo, "ELIMINAR", antes, null);
                return Resultado(true, $"Regla de comentario #{id} eliminada.", "");
            }
            return Resultado(false, "", $"No se pudo eliminar la regla de comentario #{id}.");
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DuplicarComentario(int id)
        {
            var original = await _reglaComentarioDAO.ObtenerPorIdAsync(id);
            if (original == null) return Resultado(false, "", $"No existe la regla de comentario #{id}.");

            var todas = await _reglaComentarioDAO.ObtenerTodasAsync();
            var existentes = todas.Select(r => r.Codigo).Where(c => !string.IsNullOrEmpty(c)).Cast<string>();

            var copia = new ReglaComentario
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo, existentes),
                Campo = original.Campo,
                Tabla = original.Tabla,
                Severidad = original.Severidad,
                Descripcion = original.Descripcion, // Ya no pone [Copia]
                TipoValidacion = original.TipoValidacion,
                Parametro1 = original.Parametro1,
                Parametro2 = original.Parametro2,
                Activa = false,
                Orden = 0,
                categoria = original.categoria
            };

            var idNuevo = await _reglaComentarioDAO.CrearAsync(copia);
            if (idNuevo > 0)
            {
                copia.IdReglaComentario = idNuevo;
                await Auditar(TablaComentario, idNuevo, copia.Codigo, "DUPLICAR", Serializar(original), Serializar(copia));
                return Resultado(true, $"Regla duplicada como #{idNuevo} (desactivada).", "");
            }
            return Resultado(false, "", "No se pudo duplicar la regla.");
        }



        // =========================================================
        // Helpers
        // =========================================================

        private async Task<(ReglaValidacion? Regla, string? Error)> CargarGeneralSiEditable(int id)
        {
            var regla = await _reglaDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla #{id}.");
            return (regla, null);
        }

        private async Task<(ReglaCategoria? Regla, string? Error)> CargarCategoriaSiEditable(int id)
        {
            var regla = await _reglaCategoriaDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla de categoria #{id}.");
            return (regla, null);
        }

        private async Task<(ReglaComentario? Regla, string? Error)> CargarComentarioSiEditable(int id)
        {
            var regla = await _reglaComentarioDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla de comentario #{id}.");
            return (regla, null);
        }



        // Anti-zombie eliminado temporalmente. Antes habia un enum AmbitoRegla
        // y un metodo ValidarTipoConocido que rechazaba en los Crear* las
        // reglas con TipoValidacion no registrado en TipoReglaMetadata. Si se
        // necesita reactivar, recuperar la implementacion del git log (estaba
        // antes de "Genera un codigo unico para la duplicacion...").

        // Genera un codigo unico para la duplicacion incrementando un contador
        // en el sufijo "-COPY-N":
        //   "REG-001"        -> "REG-001-COPY"
        //   "REG-001-COPY"   -> "REG-001-COPY-2"
        //   "REG-001-COPY-2" -> "REG-001-COPY-3"
        // Asi se evita la concatenacion en cadena ("-COPY22") que producia el
        // formato anterior tras varias duplicaciones.
        private static string GenerarCodigoDuplicado(string original, IEnumerable<string> codigosExistentes)
        {
            // Si la original no tiene código (caso muy raro), generamos uno genérico
            if (string.IsNullOrWhiteSpace(original))
                return $"REG-{Guid.NewGuid():N}".Substring(0, 10).ToUpper();

            // 1. Extraer el prefijo de la regla original (ej: sacamos "CMT" de "CMT-050")
            var partes = original.Split('-');
            var prefijo = partes[0].ToUpperInvariant();

            // 2. Buscar el número más alto que exista con ese prefijo en toda la base de datos
            int maxNumero = 0;
            foreach (var codigo in codigosExistentes)
            {
                if (!string.IsNullOrWhiteSpace(codigo) && codigo.StartsWith(prefijo + "-", StringComparison.OrdinalIgnoreCase))
                {
                    // Extraemos solo la parte numérica (lo que va después del guion)
                    var resto = codigo.Substring(prefijo.Length + 1);
                    if (int.TryParse(resto, out int num))
                    {
                        if (num > maxNumero) maxNumero = num;
                    }
                }
            }

            // 3. Generar el siguiente código libre sumando 1 al máximo encontrado
            var hashExistentes = new HashSet<string>(codigosExistentes, StringComparer.OrdinalIgnoreCase);
            int siguiente = maxNumero + 1;

            // Formateamos para que siempre tenga al menos 3 dígitos (ej: 51 -> 051)
            var sugerencia = $"{prefijo}-{siguiente:D3}";

            // 4. Bucle de seguridad por si acaso ese código exacto ya estuviera cogido
            while (hashExistentes.Contains(sugerencia))
            {
                siguiente++;
                sugerencia = $"{prefijo}-{siguiente:D3}";
            }

            return sugerencia;
        }

        // Auditoria envuelta en try/catch: un fallo al registrar la auditoria
        // NO debe revertir la accion ya aplicada en BD (el cambio ya esta
        // commiteado por el DAO correspondiente). Solo dejamos rastro en log
        // para que un admin lo investigue.
        private async Task Auditar(string tablaRegla, int? idRegla, string? codigo, string accion, string? antes, string? despues, string? razon = null)
        {
            var mId = HttpContext.Session.GetInt32("ManagerID");
            var mName = HttpContext.Session.GetString("ManagerName");
            try { await _auditoriaDAO.RegistrarAsync(tablaRegla, idRegla, codigo, accion, mId, mName, antes, despues, razon); }
            catch (Exception ex) { _logger.LogError(ex, "Error auditoria"); }
        }


        // Limites de la descripcion: refleja la columna NVARCHAR(500) en BD.
        // Se valida server-side aunque la UI ya limite con maxlength, para
        // proteger contra POST manuales.
        private const int DescripcionMinimaCaracteres = 5;
        private const int DescripcionMaximaCaracteres = 500;

        private string? ValidarDescripcion(string? descripcion)
        {
            if (string.IsNullOrWhiteSpace(descripcion))
                return "La descripcion es obligatoria.";
            var trimmed = descripcion.Trim();
            if (trimmed.Length < DescripcionMinimaCaracteres)
                return $"La descripcion debe tener al menos {DescripcionMinimaCaracteres} caracteres.";
            if (trimmed.Length > DescripcionMaximaCaracteres)
                return $"La descripcion no puede exceder {DescripcionMaximaCaracteres} caracteres.";
            return null;
        }

       
        private static string? Serializar<T>(T? obj) where T : class => obj == null ? null : JsonSerializer.Serialize(obj);
        private IActionResult Resultado(bool ok, string mOk, string mErr)
        {
            var msg = ok ? mOk : mErr;
            var tipo = ok ? "success" : "danger";
            if (string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
                return Json(new { ok, mensaje = msg, tipo });
            TempData["Mensaje"] = msg; TempData["TipoMensaje"] = tipo;
            return RedirectToAction(nameof(Index));
        }

        private IActionResult ResultadoConDisplay(bool ok, string mensajeExito, string mensajeError, string parametrosDisplay)
        {
            var mensaje = ok ? mensajeExito : mensajeError;
            var tipo = ok ? "success" : "danger";

            if (EsAjax())
                return Json(new { ok, mensaje, tipo, parametrosDisplay });

            TempData["Mensaje"] = mensaje;
            TempData["TipoMensaje"] = tipo;
            return RedirectToAction(nameof(Index));
        }

        private bool EsAjax() =>
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

   
    }
}
