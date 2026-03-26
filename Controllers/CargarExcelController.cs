using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;
using System;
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
        private readonly CurrentRequestStatusDAO _currentRequestStatusDAO;
        private readonly CodigoDePagoDAO _codigoDePagoDAO;

        // Instanciamos los DAOs necesarios
        public CargarExcelController(
            ExcelReaderService excelService,
            ManagerDAO managerDAO,
            EmpleadoDAO empleadoDAO,
            SolicitudDAO solicitudDAO,
            CurrentRequestStatusDAO currentRequestStatusDAO,
            CodigoDePagoDAO codigoDePagoDAO)
        {
            _excelService = excelService;
            _managerDAO = managerDAO;
            _empleadoDAO = empleadoDAO;
            _solicitudDAO = solicitudDAO;
            _currentRequestStatusDAO = currentRequestStatusDAO;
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
                var (empleados, managers, estatus, codigos, solicitudes) = _excelService.LeerArchivoExcelRelacional(filePath);

                await _empleadoDAO.InsertarListaAsync(empleados);
                await _managerDAO.InsertarListaAsync(managers);

                // Insertamos las 2 nuevas tablas maestras primero
                await _currentRequestStatusDAO.InsertarListaAsync(estatus);
                await _codigoDePagoDAO.InsertarListaAsync(codigos);

                // Finalmente las solicitudes (y dentro se insertan los detalles)
                await _solicitudDAO.InsertarListaAsync(solicitudes);

                System.IO.File.Delete(filePath);

                // Preparar mensaje con resumen detallado separando errores y warnings
                var resumenHtml = $@"
                    <div class='alert alert-success'>
                        <h4> Importación completada con éxito</h4>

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