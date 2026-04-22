using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Administracion de las reglas de validacion.
    /// Permite activar/desactivar, cambiar severidad y editar parametros
    /// tanto de las reglas genericas (ReglasValidacion) como de las reglas
    /// por categoria (ReglasCategoria). El filtro [Autenticado] asegura que
    /// solo managers con sesion valida puedan entrar.
    ///
    /// Cada accion POST admite dos modos:
    ///  - Envio normal (form post)  -> redirect a Index con TempData (fallback sin JS).
    ///  - Envio AJAX (fetch)        -> JSON con { ok, mensaje, tipo }
    ///                                  para que la vista actualice in-place
    ///                                  sin recargar ni perder el scroll o la pestana.
    ///
    /// Antes de cualquier UPDATE se consulta TipoReglaMetadata.EsBloqueada(...)
    /// y si la regla esta bloqueada por tipo (SoloLectura) o por codigo
    /// (CodigosBloqueados) se rechaza con 200 OK + { ok: false, ... }.
    /// </summary>
    [Autenticado]
    public class ReglasController : Controller
    {
        private readonly ReglaValidacionDAO _reglaDAO;
        private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
        private readonly ReglaComentarioDAO _reglaComentarioDAO;
        private readonly PrefijoEmpresaDAO _prefijoDAO;

        // Lista blanca para evitar que alguien mande un valor arbitrario
        // al endpoint de severidad (aunque el select lo limita, el POST no).
        private static readonly HashSet<string> SeveridadesValidas =
            new(ReglasAdminViewModel.SeveridadesDisponibles, StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> PaisesValidos =
            new(ReglasAdminViewModel.PaisesDisponibles, StringComparer.OrdinalIgnoreCase);

        public ReglasController(
            ReglaValidacionDAO reglaDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ReglaComentarioDAO reglaComentarioDAO,
            PrefijoEmpresaDAO prefijoDAO)
        {
            _reglaDAO = reglaDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _reglaComentarioDAO = reglaComentarioDAO;
            _prefijoDAO = prefijoDAO;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new ReglasAdminViewModel
            {
                Generales = await _reglaDAO.ObtenerTodasAsync(),
                Categoria = await _reglaCategoriaDAO.ObtenerTodasAsync(),
                Comentarios = await _reglaComentarioDAO.ObtenerTodasAsync(),
                Prefijos = await _prefijoDAO.ObtenerTodosAsync()
            };
            return View(vm);
        }

        // =========================================================
        // REGLAS GENERALES (ReglasValidacion)
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleGeneral(int id, bool activa)
        {
            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var ok = await _reglaDAO.ActualizarActivaAsync(id, activa);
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

            var ok = await _reglaDAO.ActualizarSeveridadAsync(id, severidad.ToUpperInvariant());
            return Resultado(ok,
                $"Severidad de regla #{id} cambiada a {severidad.ToUpperInvariant()}.",
                $"No se pudo actualizar la severidad de la regla #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParametrosGeneral(int id, string? parametro1, string? parametro2)
        {
            var (regla, error) = await CargarGeneralSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            if (!info.UsaAlgunParametro)
                return Resultado(false, "",
                    $"La regla '{regla.TipoValidacion}' no admite parametros.");

            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2);
            var ok = await _reglaDAO.ActualizarParametrosAsync(id, p1, p2);
            var display = TipoReglaMetadata.FormatearParametros(info, p1, p2);
            return ResultadoConDisplay(ok,
                $"Parametros de regla #{id} actualizados.",
                $"No se pudo actualizar los parametros de la regla #{id}.",
                display);
        }

        // =========================================================
        // REGLAS DE CATEGORIA (ReglasCategoria)
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCategoria(int id, bool activa, string categoria)
        {
            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var ok = await _reglaCategoriaDAO.ActualizarActivaAsync(id, activa, categoria ?? string.Empty);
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

            var ok = await _reglaCategoriaDAO.ActualizarSeveridadAsync(id, severidad.ToUpperInvariant(), categoria ?? string.Empty);
            return Resultado(ok,
                $"Severidad de regla de categoria #{id} cambiada a {severidad.ToUpperInvariant()}.",
                $"No se pudo actualizar la severidad de la regla de categoria #{id}.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParametrosCategoria(int id, string? parametro1, string? parametro2, string categoria)
        {
            var (regla, error) = await CargarCategoriaSiEditable(id);
            if (regla == null) return Resultado(false, "", error!);

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            if (!info.UsaAlgunParametro)
                return Resultado(false, "",
                    $"La regla '{regla.TipoValidacion}' no admite parametros.");

            var (p1, p2) = TipoReglaMetadata.NormalizarParametros(info, parametro1, parametro2);
            var ok = await _reglaCategoriaDAO.ActualizarParametrosAsync(id, p1, p2, categoria ?? string.Empty);
            var display = TipoReglaMetadata.FormatearParametros(info, p1, p2);
            return ResultadoConDisplay(ok,
                $"Parametros de regla de categoria #{id} actualizados.",
                $"No se pudo actualizar los parametros de la regla de categoria #{id}.",
                display);
        }

        // =========================================================
        // REGLAS DE COMENTARIOS (ReglasComentario)
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleComentario(int id, bool activa)
        {
            var ok = await _reglaComentarioDAO.ActualizarActivaAsync(id, activa);
            return Resultado(ok,
                activa ? $"Regla de comentario #{id} activada." : $"Regla de comentario #{id} desactivada.",
                $"No se pudo actualizar la regla de comentario #{id}.");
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

        /// <summary>
        /// Busca una regla general por id y la devuelve solo si no esta
        /// bloqueada para edicion. Si no existe o esta bloqueada, devuelve
        /// null + mensaje de error apto para el usuario.
        /// </summary>
        private async Task<(ReglaValidacion? Regla, string? Error)> CargarGeneralSiEditable(int id)
        {
            var regla = (await _reglaDAO.ObtenerTodasAsync()).FirstOrDefault(r => r.IdRegla == id);
            if (regla == null)
                return (null, $"No existe la regla #{id}.");

            var info = TipoReglaMetadata.InfoGeneral(regla.TipoValidacion);
            if (TipoReglaMetadata.EsBloqueada(regla.Codigo, info))
                return (null, $"La regla {regla.Codigo} esta bloqueada y no puede modificarse desde la UI.");

            return (regla, null);
        }

        /// <summary>Version para reglas de categoria.</summary>
        private async Task<(ReglaCategoria? Regla, string? Error)> CargarCategoriaSiEditable(int id)
        {
            var regla = (await _reglaCategoriaDAO.ObtenerTodasAsync()).FirstOrDefault(r => r.IdReglaCategoria == id);
            if (regla == null)
                return (null, $"No existe la regla de categoria #{id}.");

            var info = TipoReglaMetadata.InfoCategoria(regla.TipoValidacion);
            if (TipoReglaMetadata.EsBloqueada(regla.Codigo, info))
                return (null, $"La regla {regla.Codigo} esta bloqueada y no puede modificarse desde la UI.");

            return (regla, null);
        }

        /// <summary>
        /// Decide la respuesta segun sea AJAX o submit clasico.
        /// AJAX: JSON con { ok, mensaje, tipo }.
        /// Clasico: redirect a Index con TempData.
        /// </summary>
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

        /// <summary>
        /// Variante que incluye el texto ya formateado de la celda "Parametros"
        /// para que el JS pueda pintar la etiqueta bonita (ej. "Lunes (Monday)")
        /// sin tener que conocer la metadata.
        /// </summary>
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
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest",
                          StringComparison.OrdinalIgnoreCase);
    }
}
