using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Filters;
using ProyectoExcel.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Importa el Excel maestro de solicitudes a la base de datos. Recibe el
    /// archivo desde el formulario web, lo descompone con <see cref="ExcelReaderService"/>
    /// en 6 listas normalizadas (empleados, managers, estados, codigos de pago,
    /// subtipos, solicitudes) y persiste cada una con su DAO en una transaccion.
    /// </summary>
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

        private readonly DbConnection _db;

        public CargarExcelController(
            ExcelReaderService excelReader,
            EmpleadoDAO empleadoDAO,
            ManagerDAO managerDAO,
            SolicitudDAO solicitudDAO,
            CurrentRequestStatusDAO statusDAO,
            CodigoDePagoDAO codigoDePagoDAO,
            SubtipoValidoDAO subtipoDAO,
            DbConnection db)
        {
            _excelReader = excelReader;
            _empleadoDAO = empleadoDAO;
            _managerDAO = managerDAO;
            _solicitudDAO = solicitudDAO;
            _statusDAO = statusDAO;
            _codigoDePagoDAO = codigoDePagoDAO;
            _subtipoDAO = subtipoDAO;
            _db = db;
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

                // Guardar todo en una sola transaccion para consistencia y rendimiento
                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();
                using var transaccion = (MySqlTransaction)await conexion.BeginTransactionAsync();

                try
                {
                    await _empleadoDAO.InsertarListaAsync(empleados, conexion, transaccion);
                    await _managerDAO.InsertarListaAsync(managers, conexion, transaccion);
                    await _statusDAO.InsertarListaAsync(status, conexion, transaccion);
                    await _codigoDePagoDAO.InsertarListaAsync(codigos, conexion, transaccion);
                    await _subtipoDAO.InsertarListaAsync(subtipos, conexion, transaccion);
                    await _solicitudDAO.InsertarListaAsync(solicitudes, conexion, transaccion);

                    await transaccion.CommitAsync();
                }
                catch
                {
                    await transaccion.RollbackAsync();
                    throw;
                }

                // Registro en auditoria: una entrada por archivo cargado,
                // para que aparezca en /Registro como "Carga Excel".
                int idRepresentativo = solicitudes.FirstOrDefault()?.IdSolicitud ?? 0;
                string valoresJson =
                    $"{{\"archivo\":\"{archivoExcel.FileName}\"," +
                    $"\"solicitudes\":{solicitudes.Count}," +
                    $"\"empleados\":{empleados.Count}," +
                    $"\"managers\":{managers.Count}}}";

                await _solicitudDAO.RegistrarEnAuditoriaAsync(
                    idRepresentativo,
                    accion: "CARGAR_EXCEL",
                    campo: null,
                    razon: $"Carga de {archivoExcel.FileName} ({solicitudes.Count} solicitudes)",
                    valoresDespues: valoresJson);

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
