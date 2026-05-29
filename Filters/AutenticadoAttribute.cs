using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ProyectoExcel.Filters
{
    /// <summary>
    /// Filtro de autorizacion simplificado: comprueba que la sesion tenga
    /// <c>ManagerID</c> (creado por el LoginController al pulsar "Iniciar
    /// sesion"). Si no, redirige a la pagina de login. Respeta
    /// <see cref="AllowAnonymousAttribute"/> a nivel de action.
    /// </summary>
    public class AutenticadoAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            // Respetar [AllowAnonymous] sobre el action concreto
            if (context.ActionDescriptor.EndpointMetadata.OfType<AllowAnonymousAttribute>().Any())
            {
                base.OnActionExecuting(context);
                return;
            }

            var managerId = context.HttpContext.Session.GetInt32("ManagerID");
            if (managerId == null)
            {
                context.Result = new RedirectToActionResult("Index", "Login", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }
}
