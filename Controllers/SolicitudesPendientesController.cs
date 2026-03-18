using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models;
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


        // GET: SolicitudesPendientes/Details/id
        public async Task<IActionResult> Details(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            return View(solicitud);
        }

        // GET: SolicitudesPendientes/Edit/id
        public async Task<IActionResult> Edit(int id)
        {
            var solicitud = await _solicitudDAO.ObtenerPorIdAsync(id);
            if (solicitud == null) return NotFound();

            return View(solicitud);
        }

        // POST: SolicitudesPendientes/Edit/id
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Solicitud solicitud)
        {
            if (id != solicitud.IdSolicitud) return NotFound();

            if (ModelState.IsValid)
            {
                await _solicitudDAO.ActualizarAsync(solicitud);
                return RedirectToAction(nameof(Index));
            }
            return View(solicitud);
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