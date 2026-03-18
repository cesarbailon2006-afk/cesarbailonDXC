using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    public class SolicitudesPendientesController : Controller
    {
        private readonly SolicitudDAO _solicitudDAO;

        
        public SolicitudesPendientesController(SolicitudDAO solicitudDAO)
        {
            _solicitudDAO = solicitudDAO;
        }

        public async Task<IActionResult> Index()
        {
            // Obtenemos la lista y se la pasamos a la vista
            var solicitudes = await _solicitudDAO.ObtenerTodasAsync();
            return View(solicitudes);
        }

        //boton validar
        [HttpPost]
        public async Task<IActionResult> Validar(int id)
        {
            if (id > 0)
            {
                // Llamamos al DAO para actualizar la base de datos
                await _solicitudDAO.ValidarSolicitudAsync(id);
            }

            // Recargamos la página 
            return RedirectToAction(nameof(Index));
        }
    }
}