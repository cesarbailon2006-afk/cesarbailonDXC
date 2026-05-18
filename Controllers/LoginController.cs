using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Flujos de login / logout / AccessDenied / revalidacion de sesion.
    /// NO lleva [Autenticado] (a diferencia del resto) porque sus actions
    /// tienen que ser accesibles antes de que el usuario este autenticado.
    /// La autenticacion real la dispara Microsoft.Identity.Web via OIDC con
    /// Azure AD; este controller solo maneja las pantallas auxiliares.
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
            // Si ya esta autenticado y tiene sesion, ir directo a la app
            if (User?.Identity != null && User.Identity.IsAuthenticated
                && HttpContext.Session.GetInt32("ManagerID") != null)
            {
                return RedirectToAction("Index", "Home");
            }

            // Mostrar pagina con boton "Iniciar sesion con Microsoft"
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied(string? reason)
        {
            ViewBag.Reason = reason;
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

            return RedirectToAction("Index", "Home");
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

            // Eliminar cookies de OpenIdConnect residuales (nonce, correlacion)
            // que pueden interferir con el nuevo flujo de autenticacion
            foreach (var cookie in Request.Cookies.Keys)
            {
                if (cookie.StartsWith(".AspNetCore.OpenIdConnect") ||
                    cookie.StartsWith(".AspNetCore.Correlation"))
                {
                    Response.Cookies.Delete(cookie);
                }
            }

            // Cerrar sesion en Microsoft y en la app, luego re-autenticar con selector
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
        /// Despues del logout, inicia un nuevo login forzando prompt=select_account.
        /// El parametro se propaga en OnRedirectToIdentityProvider junto con la
        /// limpieza de login_hint para evitar pre-seleccion automatica.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public IActionResult LoginConSelector()
        {
            // Limpiar cookies de autenticacion residuales por si el sign-out no fue completo
            foreach (var cookie in Request.Cookies.Keys)
            {
                if (cookie.StartsWith(".AspNetCore."))
                {
                    Response.Cookies.Delete(cookie);
                }
            }

            return Challenge(new AuthenticationProperties
            {
                RedirectUri = Url.Action("Index", "Home"),
                Items = { { "prompt", "select_account" } }
            });
        }
    }
}
