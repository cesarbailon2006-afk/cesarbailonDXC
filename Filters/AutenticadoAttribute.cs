using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ProyectoExcel.Filters
{
    /// <summary>
    /// Atributo que aplica triple verificacion antes de ejecutar cada action:
    /// (1) usuario autenticado con Azure AD, (2) el email es un manager
    /// reconocido en BD, (3) la sesion tiene <c>ManagerID</c>. Si falla
    /// alguna, redirige al flujo adecuado (challenge OIDC, AccessDenied o
    /// RevalidateSession). Respeta <see cref="AllowAnonymousAttribute"/> a
    /// nivel de action concreto para no romper pantallas publicas (login,
    /// BD despertando).
    /// </summary>
    public class AutenticadoAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            // Respetar [AllowAnonymous] sobre el action concreto, igual que hace
            // AuthorizeAttribute. Sin esto, una accion publica dentro de un controller
            // [Autenticado] se bloquearia y romperia flujos como la pantalla de
            // espera mientras la BD esta despertando o el login OIDC.
            if (context.ActionDescriptor.EndpointMetadata.OfType<AllowAnonymousAttribute>().Any())
            {
                base.OnActionExecuting(context);
                return;
            }

            var user = context.HttpContext.User;

            // 1. Verificar autenticacion con Azure AD
            if (user?.Identity == null || !user.Identity.IsAuthenticated)
            {
                context.Result = new ChallengeResult();
                return;
            }

            // 2. Verificar que el usuario es un manager reconocido
            if (user.HasClaim("ManagerLookupFailed", "true"))
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Login", null);
                return;
            }

            // 3. Verificar que la sesion tiene ManagerID (puede haber expirado)
            var managerId = context.HttpContext.Session.GetInt32("ManagerID");
            if (managerId == null)
            {
                // Sesion expirada pero token Azure AD sigue valido -> revalidar
                context.Result = new RedirectToActionResult("RevalidateSession", "Login", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }
}
