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


        [HttpPost]
        public async Task<IActionResult> ValidarTodas()
        {
            await _solicitudDAO.ValidarTodasAsync();
            return RedirectToAction("Index");
        }
        //boton validar
        [HttpPost]
        public async Task<IActionResult> Validar(int id)
        {
          
            // Llamamos al DAO para actualizar la base de datos
            await _solicitudDAO.ValidarSolicitudAsync(id);
            

            // Recargamos la página 
            return RedirectToAction(nameof(Index));
        }
    }
}