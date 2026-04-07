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

        private readonly CurrentRequestStatusDAO _statusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;
        private readonly SubtipoValidoDAO _subtipoDAO;

        public CargarExcelController(
            ExcelReaderService excelReader,
            EmpleadoDAO empleadoDAO,
            ManagerDAO managerDAO,
            SolicitudDAO solicitudDAO,
            CurrentRequestStatusDAO statusDAO,
            CodigoDePagoDAO codigoDePagoDAO,
            SubtipoValidoDAO subtipoDAO) 
        {
            _excelReader = excelReader;
            _empleadoDAO = empleadoDAO;
            _managerDAO = managerDAO;
            _solicitudDAO = solicitudDAO;
            _statusDAO = statusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
            _subtipoDAO = subtipoDAO;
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

                var (empleados, managers, status, codigos, subtipos, solicitudes) = _excelReader.LeerArchivoExcelRelacional(filePath);

                // Guardar en la Base de Datos en el orden correcto
                await _empleadoDAO.InsertarListaAsync(empleados);
                await _managerDAO.InsertarListaAsync(managers);

                await _statusDAO.InsertarListaAsync(status);
                await _codigoDePagoDAO.InsertarListaAsync(codigos);

               
                await _subtipoDAO.InsertarListaAsync(subtipos);

                await _solicitudDAO.InsertarListaAsync(solicitudes);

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