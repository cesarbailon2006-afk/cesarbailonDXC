using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Administracion de las reglas de validacion genericas (tabla ReglasValidacion).
    /// Por ahora solo se permite activar o desactivar. El filtro [Autenticado]
    /// asegura que solo managers con sesion valida accedan.
    /// </summary>
    [Autenticado]
    public class ReglasController : Controller
    {
        private readonly ReglaValidacionDAO _reglaDAO;

        public ReglasController(ReglaValidacionDAO reglaDAO)
        {
            _reglaDAO = reglaDAO;
        }

        public async Task<IActionResult> Index()
        {
            var reglas = await _reglaDAO.ObtenerTodasAsync();
            return View(reglas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id, bool activa)
        {
            var ok = await _reglaDAO.ActualizarActivaAsync(id, activa);

            if (ok)
            {
                TempData["Mensaje"] = activa
                    ? $"Regla #{id} activada."
                    : $"Regla #{id} desactivada.";
                TempData["TipoMensaje"] = "success";
            }
            else
            {
                TempData["Mensaje"] = $"No se pudo actualizar la regla #{id}.";
                TempData["TipoMensaje"] = "danger";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
