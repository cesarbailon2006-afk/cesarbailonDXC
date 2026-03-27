using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    public class LoginController : Controller
    {
        private readonly ManagerDAO _managerDAO;
        private const string PasswordFija = "1234";

        public LoginController(ManagerDAO managerDAO)
        {
            _managerDAO = managerDAO;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // Si ya tiene sesión, redirigir a la página principal
            if (HttpContext.Session.GetInt32("ManagerID") != null)
            {
                return RedirectToAction("Index", "CargarExcel");
            }

            var model = new LoginViewModel
            {
                Managers = await _managerDAO.ObtenerTodosAsync()
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(LoginViewModel model)
        {
            // Recargar la lista de managers para el desplegable
            model.Managers = await _managerDAO.ObtenerTodosAsync();

            if (model.ManagerID == 0)
            {
                ModelState.AddModelError("ManagerID", "Debe seleccionar un manager.");
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Password))
            {
                ModelState.AddModelError("Password", "Debe introducir la contraseña.");
                return View(model);
            }

            // Validar que el manager existe en la base de datos
            var manager = await _managerDAO.ObtenerPorIdAsync(model.ManagerID);
            if (manager == null)
            {
                ModelState.AddModelError(string.Empty, "El manager seleccionado no es válido.");
                return View(model);
            }

            // Validar contraseña fija de prueba
            if (model.Password != PasswordFija)
            {
                ModelState.AddModelError(string.Empty, "La contraseña es incorrecta.");
                return View(model);
            }

            // Autenticación exitosa: guardar datos en sesión
            HttpContext.Session.SetInt32("ManagerID", manager.ManagerID);
            HttpContext.Session.SetString("ManagerName", manager.ManagerName ?? "Manager");

            return RedirectToAction("Index", "CargarExcel");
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
