using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    public class CargarExcelController : Controller
    {
        private readonly ExcelReaderService _excelService;
        private readonly ManagerDAO _managerDAO;
        private readonly EmpleadoDAO _empleadoDAO;
        private readonly SolicitudDAO _solicitudDAO;
        private readonly SolicitudValidationService _validationService;

        // Instanciamos los DAOs necesarios
        public CargarExcelController(
            ExcelReaderService excelService,
            ManagerDAO managerDAO,
            EmpleadoDAO empleadoDAO,
            SolicitudDAO solicitudDAO,
            SolicitudValidationService validationService)
        {
            _excelService = excelService;
            _managerDAO = managerDAO;
            _empleadoDAO = empleadoDAO;
            _solicitudDAO = solicitudDAO;
            _validationService = validationService;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> ProcesarArchivo(IFormFile archivoExcel)
        {
            if (archivoExcel == null || archivoExcel.Length == 0)
            {
                ViewBag.Error = "No se ha seleccionado ningún archivo.";
                return View("Index");
            }

            try
            {
                var filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".xlsx");
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await archivoExcel.CopyToAsync(stream);
                }

                //  Extraer los datos del Excel
                var (empleados, managers, solicitudes) = _excelService.LeerArchivoExcelRelacional(filePath);

                // CLASIFICAR solicitudes según validaciones (solo errores bloqueantes)
                _validationService.ClasificarSolicitudes(
                    solicitudes,
                    out List<Solicitud> solicitudesValidas,
                    out Dictionary<Solicitud, string> solicitudesNoValidas);

                // Obtener validación completa (con warnings) para mostrar en UI
                var validacionCompleta = _validationService.ObtenerValidacionCompleta(solicitudes);

                // Contar solicitudes con warnings (que serán resaltadas en amarillo)
                var solicitudesConWarnings = validacionCompleta
                    .Where(kv => kv.Value.TieneWarnings)
                    .Count();

                //  Insertar en base de datos 
                await _managerDAO.InsertarListaAsync(managers);
                await _empleadoDAO.InsertarListaAsync(empleados);
                await _solicitudDAO.InsertarListaAsync(solicitudes);

                System.IO.File.Delete(filePath);

                // Preparar mensaje con resumen detallado separando errores y warnings
                var resumenHtml = $@"
                    <div class='alert alert-success'>
                        <h4>✓ Importación completada con éxito</h4>
                        <p><strong>Total de solicitudes procesadas:</strong> {solicitudes.Count}</p>
                        <p><strong>Solicitudes sin errores bloqueantes:</strong> <span class='text-success'>{solicitudesValidas.Count}</span></p>
                        {(solicitudesConWarnings > 0 ? $@"<p><strong>Solicitudes con avisos (amarillo):</strong> <span class='text-warning'>⚠ {solicitudesConWarnings}</span></p>" : "")}
                        {(solicitudesNoValidas.Count > 0 ? $@"<p><strong>Solicitudes con errores bloqueantes:</strong> <span class='text-danger'>✗ {solicitudesNoValidas.Count}</span></p>" : "")}

                        {(solicitudesNoValidas.Count > 0 ? $@"
                        <hr />
                        <h5>Errores bloqueantes (requieren acción):</h5>
                        <ul style='max-height: 300px; overflow-y: auto;'>
                            {string.Join("", solicitudesNoValidas.Select(kvp => 
                                $@"<li><strong>Solicitud {kvp.Key.IdSolicitud}:</strong> <span class='text-danger'>{kvp.Value}</span></li>"))}
                        </ul>
                        " : "")}

                        {(solicitudesConWarnings > 0 ? $@"
                        <hr />
                        <h5>Avisos (revisar, pero no bloqueantes):</h5>
                        <ul style='max-height: 300px; overflow-y: auto;'>
                            {string.Join("", validacionCompleta
                                .Where(kv => kv.Value.TieneWarnings)
                                .Select(kv => 
                                    $@"<li><strong>Solicitud {kv.Key}:</strong> <span class='text-warning'>{kv.Value.ResumenWarnings}</span></li>"))}
                        </ul>
                        " : "")}

                        <p class='mt-3'><em>
                            ✓ Todas las solicitudes han sido guardadas en el sistema.
                            <br/>Las solicitudes con errores bloqueantes (rojo) requieren corrección. 
                            <br/>Las solicitudes con avisos (amarillo) se pueden revisar y corregir desde la interfaz.
                        </em></p>
                    </div>";

                ViewBag.Mensaje = resumenHtml;
            }
            catch (Exception ex)
            {
                ViewBag.Error = $"Ocurrió un error al procesar el archivo: {ex.Message}";
            }

            return View("Index");
        }
    }
}