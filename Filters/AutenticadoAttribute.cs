using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ProyectoExcel.Filters
{
    public class AutenticadoAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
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
