using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System;
using System.Linq;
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
            // Obtenemos TODAS las solicitudes
            var todasLasSolicitudes = await _solicitudDAO.ObtenerTodasAsync();

            // Mostramos TODAS las solicitudes
            // - Las sin errores bloqueantes aparecerán con Validada = true (pero pueden tener warnings)
            // - Las con errores bloqueantes aparecerán con Validada = false
            // La UI puede resaltar en amarillo las que tengan warnings en el campo Current Request Status
            return View(todasLasSolicitudes);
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

            try
            {
                await _solicitudDAO.ActualizarAsync(solicitud);

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                // Si hay un error real en la base de datos, te lo mostrará en pantalla
                ModelState.AddModelError("", "Error al guardar: " + ex.Message);
                return View(solicitud);
            }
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

        //boton desvalidar
        [HttpPost]
        public async Task<IActionResult> Desvalidar(int id)
        {
            // Llamamos al DAO para actualizar la base de datos
            await _solicitudDAO.DesvalidarSolicitudAsync(id);
            // Recargamos la página 
            return RedirectToAction(nameof(Index));
        }
    }
}