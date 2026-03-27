using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Filters;
using ProyectoExcel.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    [Autenticado]
    public class CargarExcelController : Controller
    {
        private readonly ExcelReaderService _excelReader;
        private readonly EmpleadoDAO _empleadoDAO;
        private readonly ManagerDAO _managerDAO;
        private readonly SolicitudDAO _solicitudDAO;

        // Añadimos los nuevos DAOs
        private readonly CurrentRequestStatusDAO _statusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;

        public CargarExcelController(
            ExcelReaderService excelReader,
            EmpleadoDAO empleadoDAO,
            ManagerDAO managerDAO,
            SolicitudDAO solicitudDAO,
            CurrentRequestStatusDAO statusDAO,
            CodigoDePagoDAO codigoDePagoDAO)
        {
            _excelReader = excelReader;
            _empleadoDAO = empleadoDAO;
            _managerDAO = managerDAO;
            _solicitudDAO = solicitudDAO;
            _statusDAO = statusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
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
                ViewBag.Error = "Por favor, seleccione un archivo válido.";
                return View("Index");
            }

            try
            {
                // 1. Guardar el archivo temporalmente en el servidor
                var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                var filePath = Path.Combine(uploadsFolder, archivoExcel.FileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await archivoExcel.CopyToAsync(stream);
                }

                // 2. Leer el Excel usando el servicio (ahora devuelve 5 listas)
                var (empleados, managers, status, codigos, solicitudes) = _excelReader.LeerArchivoExcelRelacional(filePath);

                // 3. Guardar en la Base de Datos en el orden correcto
                // Primero las tablas maestras (sin dependencias)
                await _empleadoDAO.InsertarListaAsync(empleados);
                await _managerDAO.InsertarListaAsync(managers);

                // NUEVO: Insertar los estados y códigos para que generen sus IDs
                await _statusDAO.InsertarListaAsync(status);
                await _codigoDePagoDAO.InsertarListaAsync(codigos);

                // Por último, las solicitudes (que dependen de todo lo anterior)
                await _solicitudDAO.InsertarListaAsync(solicitudes);

                // 4. Borrar el archivo temporal
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }

                ViewBag.Mensaje = "Archivo procesado y datos guardados correctamente en la base de datos.";
                return View("Index");
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Ocurrió un error al procesar el archivo: " + ex.Message;
                return View("Index");
            }
        }
    }
}