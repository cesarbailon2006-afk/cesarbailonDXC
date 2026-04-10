using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Controllers
{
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
            // Si ya esta autenticado y tiene sesion, ir directo a la app
            if (User?.Identity != null && User.Identity.IsAuthenticated
                && HttpContext.Session.GetInt32("ManagerID") != null)
            {
                return RedirectToAction("Index", "CargarExcel");
            }

            // Mostrar pagina con boton "Iniciar sesion con Microsoft"
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> RevalidateSession()
        {
            var email = User.FindFirst("preferred_username")?.Value
                     ?? User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction("AccessDenied");
            }

            var manager = await _managerDAO.ObtenerPorEmailAsync(email);
            if (manager == null)
            {
                return RedirectToAction("AccessDenied");
            }

            HttpContext.Session.SetInt32("ManagerID", manager.ManagerID);
            HttpContext.Session.SetString("ManagerName", manager.ManagerName ?? "Manager");

            return RedirectToAction("Index", "CargarExcel");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return SignOut(
                new AuthenticationProperties
                {
                    RedirectUri = "/"
                },
                OpenIdConnectDefaults.AuthenticationScheme,
                "Cookies"
            );
        }

        /// <summary>
        /// Cierra la sesion actual y fuerza al usuario a elegir otra cuenta de Microsoft.
        /// Se usa desde la pagina AccessDenied para cambiar de cuenta facilmente.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CambiarCuenta()
        {
            HttpContext.Session.Clear();

            // Primero cerrar sesion, luego re-autenticar forzando selector de cuentas
            return SignOut(
                new AuthenticationProperties
                {
                    RedirectUri = "/Login/LoginConSelector"
                },
                OpenIdConnectDefaults.AuthenticationScheme,
                "Cookies"
            );
        }

        /// <summary>
        /// Despues del logout, inicia un nuevo login forzando prompt=select_account
        /// para que Microsoft muestre el selector de cuentas.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public IActionResult LoginConSelector()
        {
            return Challenge(new AuthenticationProperties
            {
                RedirectUri = Url.Action("Index", "CargarExcel"),
                Items = { { "prompt", "select_account" } }
            });
        }
    }
}
