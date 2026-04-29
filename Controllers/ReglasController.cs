using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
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
        private readonly PrefijoEmpresaDAO _prefijoDAO;
        private readonly ReglaAuditoriaDAO _auditoriaDAO;
        private readonly SubtipoValidoDAO _subtipoDAO;
        private readonly IMemoryCache _cache;
        private readonly ILogger<ReglasController> _logger;

        private static readonly HashSet<string> SeveridadesValidas =
            new(ReglasAdminViewModel.SeveridadesDisponibles, StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> PaisesValidos =
            new(ReglasAdminViewModel.PaisesDisponibles, StringComparer.OrdinalIgnoreCase);
        // Captura "-COPY" o "-COPY-N" al final del codigo. Se usa para incrementar
        // el contador en duplicaciones sucesivas en lugar de concatenar "2".
        private static readonly Regex SufijoCopiaRegex =
            new(@"-COPY(?:-(\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Clave de cache para el chequeo "oportunista" de zombies en Index.
        // Se refresca cada 24h para no tumbar el rendimiento de la pagina ni
        // pegar a la BD en cada visita.
        private const string CacheKeyZombies = "zombies_chequeo";
        private static readonly TimeSpan ZombieCacheTtl = TimeSpan.FromHours(24);

        public ReglasController(
            ReglaValidacionDAO reglaDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ReglaComentarioDAO reglaComentarioDAO,
            PrefijoEmpresaDAO prefijoDAO,
            ReglaAuditoriaDAO auditoriaDAO,
            SubtipoValidoDAO subtipoDAO,
            IMemoryCache cache,
            ILogger<ReglasController> logger)
        {
            _reglaDAO = reglaDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _reglaComentarioDAO = reglaComentarioDAO;
            _prefijoDAO = prefijoDAO;
            _auditoriaDAO = auditoriaDAO;
            _subtipoDAO = subtipoDAO;
            _cache = cache;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new ReglasAdminViewModel
            {
                Generales = await _reglaDAO.ObtenerTodasAsync(),
                Categoria = await _reglaCategoriaDAO.ObtenerTodasAsync(),
                Comentarios = await _reglaComentarioDAO.ObtenerTodasAsync(),
                Prefijos = await _prefijoDAO.ObtenerTodosAsync(),
                Auditoria = await _auditoriaDAO.ObtenerRecientesAsync(50),
                SubtiposPorCategoria = await CargarSubtiposPorCategoriaAsync()
            };

            // Chequeo oportunista de zombies (cacheado 24h para no recalcular
            // en cada carga). Reutilizamos las listas que ya leimos arriba
            // en lugar de re-consultar la BD.
            vm.Zombies = await _cache.GetOrCreateAsync(CacheKeyZombies, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = ZombieCacheTtl;
                return Task.FromResult(DetectarZombies(vm.Generales, vm.Categoria, vm.Comentarios));
            }) ?? new ReglasZombiesViewModel();

            return View(vm);
        }

        // =========================================================
        // AUDITORIA DE REGLAS ZOMBIE
        // Detecta filas en BD cuyo TipoValidacion no esta en TipoReglaMetadata.
        // Causas tipicas: INSERT directo en SQL, rollback, divergencia de
        // ramas, typos en seeds. La validacion en los endpoints Crear* solo
        // bloquea la via "POST manual"; este chequeo cubre las demas.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AuditarZombies()
        {
            var generales = await _reglaDAO.ObtenerTodasAsync();
            var categoria = await _reglaCategoriaDAO.ObtenerTodasAsync();
            var comentarios = await _reglaComentarioDAO.ObtenerTodasAsync();

            var resultado = DetectarZombies(generales, categoria, comentarios);

            // Refrescar la cache para que el banner de Index quede al dia.
            _cache.Set(CacheKeyZombies, resultado, ZombieCacheTtl);

            if (resultado.HayZombies)
            {
                _logger.LogWarning(
                    "Auditoria manual: detectados {Total} zombies (G:{G} C:{C} M:{M})",
                    resultado.Total, resultado.Generales.Count,
                    resultado.Categoria.Count, resultado.Comentarios.Count);
            }

            return Json(new
            {
                ok = true,
                total = resultado.Total,
                generales = resultado.Generales,
                categoria = resultado.Categoria,
                comentarios = resultado.Comentarios,
                fechaChequeo = resultado.FechaChequeo
            });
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

        private static ReglasZombiesViewModel DetectarZombies(
            List<ReglaValidacion> generales,
            List<ReglaCategoria> categoria,
            List<ReglaComentario> comentarios)
        {
            return new ReglasZombiesViewModel
            {
                FechaChequeo = DateTime.UtcNow,
                Generales = generales
                    .Where(r => !TipoReglaMetadata.EsTipoGeneralValido(r.TipoValidacion))
                    .Select(r => new ReglaZombieInfo
                    {
                        Id = r.IdRegla,
                        Codigo = r.Codigo,
                        TipoValidacion = r.TipoValidacion,
                        Severidad = r.Severidad,
                        Descripcion = r.Descripcion,
                        Activa = r.Activa
                    }).ToList(),
                Categoria = categoria
                    .Where(r => !TipoReglaMetadata.EsTipoCategoriaValido(r.TipoValidacion))
                    .Select(r => new ReglaZombieInfo
                    {
                        Id = r.IdReglaCategoria,
                        Codigo = r.Codigo,
                        TipoValidacion = r.TipoValidacion,
                        Severidad = r.Severidad,
                        Descripcion = r.Descripcion,
                        Activa = r.Activa
                    }).ToList(),
                Comentarios = comentarios
                    .Where(r => !TipoReglaMetadata.EsTipoComentarioValido(r.TipoValidacion))
                    .Select(r => new ReglaZombieInfo
                    {
                        Id = r.IdReglaComentario,
                        Codigo = r.Codigo,
                        TipoValidacion = r.TipoValidacion,
                        Severidad = r.Severidad,
                        Descripcion = r.Descripcion,
                        Activa = r.Activa
                    }).ToList()
            };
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
        public async Task<IActionResult> ParametrosGeneral(int id, string? parametro1, string? parametro2, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            if (!info.UsaAlgunParametro)
                return Resultado(false, "", $"La regla '{regla.TipoValidacion}' no admite parametros.");

            var antes = Serializar(regla);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2);
            var ok = await _reglaDAO.ActualizarParametrosAsync(id, p1, p2);
            var display = TipoReglaMetadata.FormatearParametros(info, p1, p2);
            if (ok)
            {
                regla.Parametro1 = p1;
                regla.Parametro2 = p2;
                await Auditar(TablaGeneral, id, regla.Codigo, "PARAMETROS", antes, Serializar(regla), razon!.Trim());
            }
            return ResultadoConDisplay(ok,
                $"Parametros de regla #{id} actualizados.",
                $"No se pudo actualizar los parametros de la regla #{id}.",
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

            var errorTipo = ValidarTipoConocido(regla.TipoValidacion, AmbitoRegla.General);
            if (errorTipo != null) return Resultado(false, "", errorTipo);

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
        public async Task<IActionResult> EliminarGeneral(int id, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaGeneral, null, regla.Codigo, "ELIMINAR", antes, null, razon!.Trim());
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

            var copia = new ReglaValidacion
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo),
                Campo = original.Campo,
                Tabla = original.Tabla,
                Severidad = original.Severidad,
                Descripcion = $"[Copia] {original.Descripcion}",
                TipoValidacion = original.TipoValidacion,
                CampoRuta = original.CampoRuta,
                Parametro1 = original.Parametro1,
                Parametro2 = original.Parametro2,
                Activa = false, // la copia se crea desactivada para forzar revision
                Orden = 0       // se recalcula al final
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReordenarGenerales([FromBody] List<OrdenItem> items)
        {
            if (items == null || items.Count == 0) return Resultado(false, "", "Sin datos para reordenar.");

            var mapa = items.ToDictionary(i => i.Id, i => i.Orden);
            var filas = await _reglaDAO.ActualizarOrdenBatchAsync(mapa);
            if (filas > 0)
                await Auditar(TablaGeneral, null, null, "REORDENAR", null, Serializar(items));
            return Resultado(filas > 0, $"Orden actualizado ({filas} reglas).", "No se pudo actualizar el orden.");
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
        public async Task<IActionResult> ParametrosCategoria(int id, string? parametro1, string? parametro2, string categoria, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            if (!info.UsaAlgunParametro)
                return Resultado(false, "", $"La regla '{regla.TipoValidacion}' no admite parametros.");

            var antes = Serializar(regla);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2);
            var ok = await _reglaCategoriaDAO.ActualizarParametrosAsync(id, p1, p2, categoria ?? string.Empty);
            var display = TipoReglaMetadata.FormatearParametros(info, p1, p2);
            if (ok)
            {
                regla.Parametro1 = p1;
                regla.Parametro2 = p2;
                await Auditar(TablaCategoria, id, regla.Codigo, "PARAMETROS", antes, Serializar(regla), razon!.Trim());
            }
            return ResultadoConDisplay(ok,
                $"Parametros de regla de categoria #{id} actualizados.",
                $"No se pudo actualizar los parametros de la regla de categoria #{id}.",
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

            var errorTipo = ValidarTipoConocido(regla.TipoValidacion, AmbitoRegla.Categoria);
            if (errorTipo != null) return Resultado(false, "", errorTipo);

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
                return Resultado(true, $"Regla de categoria creada con id #{idNuevo}.", "");
            }
            return Resultado(false, "", "No se pudo crear la regla.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarCategoria(int id, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaCategoriaDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaCategoria, null, regla.Codigo, "ELIMINAR", antes, null, razon!.Trim());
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

            var copia = new ReglaCategoria
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo),
                Categoria = original.Categoria,
                TipoValidacion = original.TipoValidacion,
                Severidad = original.Severidad,
                Descripcion = $"[Copia] {original.Descripcion}",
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReordenarCategorias([FromBody] List<OrdenItem> items)
        {
            if (items == null || items.Count == 0) return Resultado(false, "", "Sin datos para reordenar.");

            var mapa = items.ToDictionary(i => i.Id, i => i.Orden);
            var filas = await _reglaCategoriaDAO.ActualizarOrdenBatchAsync(mapa);
            if (filas > 0)
                await Auditar(TablaCategoria, null, null, "REORDENAR", null, Serializar(items));
            return Resultado(filas > 0, $"Orden actualizado ({filas} reglas).", "No se pudo actualizar el orden.");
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
        public async Task<IActionResult> ParametrosComentario(int id, string? parametro1, string? parametro2, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoComentario(regla.TipoValidacion);
            if (!info.UsaAlgunParametro)
                return Resultado(false, "", $"La regla '{regla.TipoValidacion}' no admite parametros.");

            var antes = Serializar(regla);
            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2);
            var ok = await _reglaComentarioDAO.ActualizarParametrosAsync(id, p1, p2);
            var display = TipoReglaMetadata.FormatearParametros(info, p1, p2);
            if (ok)
            {
                regla.Parametro1 = p1;
                regla.Parametro2 = p2;
                await Auditar(TablaComentario, id, regla.Codigo, "PARAMETROS", antes, Serializar(regla), razon!.Trim());
            }
            return ResultadoConDisplay(ok,
                $"Parametros de regla de comentario #{id} actualizados.",
                $"No se pudo actualizar los parametros de la regla de comentario #{id}.",
                display);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearComentario(ReglaComentario regla)
        {
            var errorValidacion = ValidarReglaComun(regla.Codigo, regla.Severidad, regla.TipoValidacion);
            if (errorValidacion != null) return Resultado(false, "", errorValidacion);

            var errorTipo = ValidarTipoConocido(regla.TipoValidacion, AmbitoRegla.Comentario);
            if (errorTipo != null) return Resultado(false, "", errorTipo);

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
                return Resultado(true, $"Regla de comentario creada con id #{idNuevo}.", "");
            }
            return Resultado(false, "", "No se pudo crear la regla.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarComentario(int id, string? razon)
        {
            var errorRazon = ValidarRazonCambio(razon);
            if (errorRazon != null) return Resultado(false, "", errorRazon);

            var (regla, error) = await CargarComentarioSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var antes = Serializar(regla);
            var eliminada = await _reglaComentarioDAO.EliminarAsync(id);
            if (eliminada != null)
            {
                await Auditar(TablaComentario, null, regla.Codigo, "ELIMINAR", antes, null, razon!.Trim());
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

            var copia = new ReglaComentario
            {
                Codigo = GenerarCodigoDuplicado(original.Codigo),
                Campo = original.Campo,
                Tabla = original.Tabla,
                Severidad = original.Severidad,
                Descripcion = $"[Copia] {original.Descripcion}",
                TipoValidacion = original.TipoValidacion,
                Parametro1 = original.Parametro1,
                Parametro2 = original.Parametro2,
                Activa = false,
                Orden = 0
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReordenarComentarios([FromBody] List<OrdenItem> items)
        {
            if (items == null || items.Count == 0) return Resultado(false, "", "Sin datos para reordenar.");

            var mapa = items.ToDictionary(i => i.Id, i => i.Orden);
            var filas = await _reglaComentarioDAO.ActualizarOrdenBatchAsync(mapa);
            if (filas > 0)
                await Auditar(TablaComentario, null, null, "REORDENAR", null, Serializar(items));
            return Resultado(filas > 0, $"Orden actualizado ({filas} reglas).", "No se pudo actualizar el orden.");
        }

        // =========================================================
        // PREFIJOS DE EMPRESA (PrefijosEmpresa)
        // =========================================================

        /// <summary>
        /// Alta/reactivacion de un prefijo WBS -> Empresa en el catalogo usado
        /// por el cross-check determinista. Valida formato del prefijo, pais
        /// soportado y no-vacio del nombre de empresa. Responde JSON/redirect
        /// segun sea AJAX.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarPrefijo(string prefijo, string pais, string empresa)
        {
            prefijo = (prefijo ?? string.Empty).Trim();
            pais = (pais ?? string.Empty).Trim();
            empresa = (empresa ?? string.Empty).Trim();

            if (prefijo.Length < 2 || prefijo.Length > 4
                || !System.Text.RegularExpressions.Regex.IsMatch(prefijo, @"^[A-Za-z]+$"))
                return Resultado(false, "", "El prefijo debe tener 2-4 letras (A-Z).");

            if (!PaisesValidos.Contains(pais))
                return Resultado(false, "", "Pais no soportado. Usa ES o PT.");

            if (string.IsNullOrWhiteSpace(empresa) || empresa.Length > 100)
                return Resultado(false, "", "Nombre de empresa obligatorio (max 100 caracteres).");

            var ok = await _prefijoDAO.UpsertAsync(prefijo, pais, empresa);
            return Resultado(ok,
                $"Prefijo {prefijo.ToUpperInvariant()} ({pais.ToUpperInvariant()}) registrado como '{empresa}'.",
                "No se pudo registrar el prefijo.");
        }

        /// <summary>
        /// Activa o desactiva un prefijo existente. No se borra nunca para
        /// preservar historico de errores CMT-005 emitidos.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePrefijo(int id, bool activo)
        {
            var ok = await _prefijoDAO.ActualizarActivoAsync(id, activo);
            return Resultado(ok,
                activo ? $"Prefijo #{id} activado." : $"Prefijo #{id} desactivado.",
                $"No se pudo actualizar el prefijo #{id}.");
        }

        // =========================================================
        // Helpers
        // =========================================================

        private async Task<(ReglaValidacion? Regla, string? Error)> CargarGeneralSiEditable(int id)
        {
            var regla = await _reglaDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla #{id}.");

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            if (TipoReglaMetadata.EsBloqueada(regla.Codigo, info))
                return (null, $"La regla {regla.Codigo} esta bloqueada y no puede modificarse desde la UI.");

            return (regla, null);
        }

        private async Task<(ReglaCategoria? Regla, string? Error)> CargarCategoriaSiEditable(int id)
        {
            var regla = await _reglaCategoriaDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla de categoria #{id}.");

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            if (TipoReglaMetadata.EsBloqueada(regla.Codigo, info))
                return (null, $"La regla {regla.Codigo} esta bloqueada y no puede modificarse desde la UI.");

            return (regla, null);
        }

        // Espejo de los helpers anteriores para reglas de comentario. Aplica la
        // misma politica de bloqueo: si la regla esta marcada como bloqueada en
        // BD (segun TipoReglaMetadata.EsBloqueada), no se permite editarla
        // desde la UI ni desde el endpoint, garantizando consistencia con
        // generales y categoria.
        private async Task<(ReglaComentario? Regla, string? Error)> CargarComentarioSiEditable(int id)
        {
            var regla = await _reglaComentarioDAO.ObtenerPorIdAsync(id);
            if (regla == null) return (null, $"No existe la regla de comentario #{id}.");

            var info = TipoReglaMetadata.InfoComentario(regla.TipoValidacion);
            if (TipoReglaMetadata.EsBloqueada(regla.Codigo, info))
                return (null, $"La regla {regla.Codigo} esta bloqueada y no puede modificarse desde la UI.");

            return (regla, null);
        }

        // Validaciones comunes a las 3 familias de reglas (codigo, severidad,
        // tipo no vacio). El chequeo "tipo registrado" se hace aparte en
        // ValidarTipoConocido segun el ambito.
        private string? ValidarReglaComun(string? codigo, string? severidad, string? tipo)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return "El codigo es obligatorio.";
            if (string.IsNullOrWhiteSpace(tipo)) return "El tipo de validacion es obligatorio.";
            if (!SeveridadesValidas.Contains(severidad ?? string.Empty)) return "Severidad no valida.";
            return null;
        }

        // ANTI-ZOMBIE: rechaza reglas con TipoValidacion no registrado en
        // TipoReglaMetadata. Sin esto, una regla con tipo desconocido se
        // guarda en BD pero el switch del Validador la ignora (regla zombie:
        // visible en admin pero sin efecto en runtime).
        private enum AmbitoRegla { General, Categoria, Comentario }

        private string? ValidarTipoConocido(string? tipo, AmbitoRegla ambito)
        {
            var (esValido, tiposDisponibles) = ambito switch
            {
                AmbitoRegla.General => (TipoReglaMetadata.EsTipoGeneralValido(tipo), TipoReglaMetadata.TiposGenerales),
                AmbitoRegla.Categoria => (TipoReglaMetadata.EsTipoCategoriaValido(tipo), TipoReglaMetadata.TiposCategoria),
                AmbitoRegla.Comentario => (TipoReglaMetadata.EsTipoComentarioValido(tipo), TipoReglaMetadata.TiposComentario),
                _ => (false, Enumerable.Empty<string>())
            };
            if (esValido) return null;
            return $"Tipo de validacion '{tipo}' no esta registrado. Tipos disponibles: {string.Join(", ", tiposDisponibles)}.";
        }

        // Genera un codigo unico para la duplicacion incrementando un contador
        // en el sufijo "-COPY-N":
        //   "REG-001"        -> "REG-001-COPY"
        //   "REG-001-COPY"   -> "REG-001-COPY-2"
        //   "REG-001-COPY-2" -> "REG-001-COPY-3"
        // Asi se evita la concatenacion en cadena ("-COPY22") que producia el
        // formato anterior tras varias duplicaciones.
        private static string GenerarCodigoDuplicado(string original)
        {
            if (string.IsNullOrWhiteSpace(original))
                return $"COPY-{Guid.NewGuid():N}".Substring(0, 10);

            var match = SufijoCopiaRegex.Match(original);
            if (!match.Success)
                return $"{original}-COPY";

            var prefijo = original.Substring(0, match.Index);
            var grupoNumero = match.Groups[1];
            var siguiente = grupoNumero.Success && int.TryParse(grupoNumero.Value, out var n)
                ? n + 1
                : 2;
            return $"{prefijo}-COPY-{siguiente}";
        }

        // Auditoria envuelta en try/catch: un fallo al registrar la auditoria
        // NO debe revertir la accion ya aplicada en BD (el cambio ya esta
        // commiteado por el DAO correspondiente). Solo dejamos rastro en log
        // para que un admin lo investigue.
        private async Task Auditar(string tablaRegla, int? idRegla, string? codigo, string accion,
            string? antes, string? despues, string? razonCambio = null)
        {
            var managerId = HttpContext.Session.GetInt32("ManagerID");
            var managerName = HttpContext.Session.GetString("ManagerName");
            try
            {
                await _auditoriaDAO.RegistrarAsync(tablaRegla, idRegla, codigo, accion,
                    managerId, managerName, antes, despues, razonCambio);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Fallo registrando auditoria para {TablaRegla} #{IdRegla} accion {Accion} (ManagerID={ManagerID})",
                    tablaRegla, idRegla, accion, managerId);
            }
        }

        // Politica de "razon del cambio" obligatoria: solo en operaciones con
        // impacto real (PARAMETROS y ELIMINAR). Toggle, severidad, crear,
        // duplicar y reordenar quedan exentos para no introducir friccion en
        // los cambios cotidianos.
        private const int RazonMinimaCaracteres = 10;

        private string? ValidarRazonCambio(string? razon)
        {
            if (string.IsNullOrWhiteSpace(razon) || razon.Trim().Length < RazonMinimaCaracteres)
                return $"La razon del cambio es obligatoria (minimo {RazonMinimaCaracteres} caracteres).";
            return null;
        }

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private static string? Serializar<T>(T? obj) where T : class =>
            obj == null ? null : JsonSerializer.Serialize(obj, JsonOpts);

        private IActionResult Resultado(bool ok, string mensajeExito, string mensajeError)
        {
            var mensaje = ok ? mensajeExito : mensajeError;
            var tipo = ok ? "success" : "danger";

            if (EsAjax())
                return Json(new { ok, mensaje, tipo });

            TempData["Mensaje"] = mensaje;
            TempData["TipoMensaje"] = tipo;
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

        /// <summary>Payload del endpoint de reordenar: lista de (IdRegla, Orden).</summary>
        public class OrdenItem
        {
            public int Id { get; set; }
            public int Orden { get; set; }
        }
    }
}
