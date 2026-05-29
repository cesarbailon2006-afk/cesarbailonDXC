using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Login simplificado para practicas: NO usa Microsoft Entra ID.
    /// El boton "Iniciar sesion" crea una sesion con el primer manager
    /// disponible en BD y redirige al dashboard.
    /// </summary>
    public class LoginController : Controller
    {
        private readonly ManagerDAO _managerDAO;

        public LoginController(ManagerDAO managerDAO)
        {
            _managerDAO = managerDAO;
        }

        [HttpGet]
        public IActionResult Index()
        {
            // Si ya hay sesion activa, ir directo al dashboard
            if (HttpContext.Session.GetInt32("ManagerID") != null)
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        /// <summary>
        /// Crea una sesion local sin pasar por ningun proveedor externo.
        /// Usa el primer manager existente en la BD; si la tabla esta vacia,
        /// arranca con un usuario de pruebas.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Entrar()
        {
            var managers = await _managerDAO.ObtenerTodosAsync();
            var manager = managers.FirstOrDefault();

            HttpContext.Session.SetInt32("ManagerID", manager?.ManagerID ?? 1);
            HttpContext.Session.SetString("ManagerName", "Practicas");

            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Login");
        }
    }
}
