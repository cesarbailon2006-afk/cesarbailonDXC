// SolicitudesPendientesController_patch.cs
//
// PATCH sobre el controller existente — no es un fichero nuevo, son los
// snippets que hay que fusionar dentro del SolicitudesPendientesController
// que YA EXISTE en Project_DXC/Controllers/.
//
// Los bloques estan marcados con // <<< NUEVO   y   // >>> FIN NUEVO
// para que sea obvio que se anade.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Pantalla central del manager: lista de solicitudes pendientes,
    /// validadas con el motor (Validador_solicitud) y separadas en dos
    /// pestanas (validas / con errores). Permite al manager revisar
    /// detalles, marcar como validada, ajustar codigos de pago y exportar
    /// el resultado a Excel.
    /// </summary>
    [Autenticado]
    public class SolicitudesPendientesController : Controller
    {
        private readonly SolicitudDAO _solicitudDAO;
        private readonly Validador_solicitud _validador;
        private readonly ExporterExcelService _excelService;

        // <<< NUEVO — inyectar el asistente IA
        private readonly IAsistenteValidacionService _asistente;
        // >>> FIN NUEVO

        public SolicitudesPendientesController(
            SolicitudDAO solicitudDAO,
            Validador_solicitud validador,
            ExporterExcelService excelService,
            // <<< NUEVO — el constructor recibe el asistente
            IAsistenteValidacionService asistente)
            // >>> FIN NUEVO
        {
            _solicitudDAO = solicitudDAO;
            _validador = validador;
            _excelService = excelService;
            // <<< NUEVO
            _asistente = asistente;
            // >>> FIN NUEVO
        }

        // ============================================================
        // Index — la accion que pinta la pantalla
        // ============================================================
        public async Task<IActionResult> Index()
        {
            // 1) Lo que ya hace el codigo actual: traer todas las solicitudes
            //    y validarlas con el motor.
            var solicitudes = await _solicitudDAO.ObtenerPendientesAsync();
            var resultado = _validador.Validar(solicitudes);  // <-- existente

            var vm = new SolicitudesPendientesViewModel
            {
                SolicitudesValidas = resultado.Validas,
            };

            // <<< NUEVO — enriquecer cada error con la sugerencia de la IA
            foreach (var sol in resultado.ConErrores)
            {
                var enriquecida = new SolicitudErronea
                {
                    IdSolicitud = sol.IdSolicitud,
                    NombreEmpleado = sol.NombreEmpleado,
                    NombreManager = sol.NombreManager,
                    Subtipo = sol.Subtipo,
                };

                foreach (var err in sol.Errores)
                {
                    var sugerencia = await _asistente.ObtenerSugerenciaAsync(
                        new SugerenciaRequest
                        {
                            SolicitudId = sol.IdSolicitud,
                            Campo = err.Campo,
                            ValorActual = err.ValorActual ?? string.Empty,
                            ReglaViolada = err.CodigoRegla,
                            ContextoFila = new Dictionary<string, string>
                            {
                                ["Manager"] = sol.NombreManager,
                                ["Empleado"] = sol.NombreEmpleado,
                                ["Subtipo"] = sol.Subtipo,
                            },
                        });

                    enriquecida.Errores.Add(new ErrorConSugerencia
                    {
                        IdSolicitud = sol.IdSolicitud,
                        IdDetalle = err.IdDetalle,
                        Campo = err.Campo,
                        ValorActual = err.ValorActual ?? string.Empty,
                        CodigoRegla = err.CodigoRegla,
                        Severidad = err.Severidad,
                        MensajeOriginal = err.Mensaje,
                        Sugerencia = sugerencia,   // puede ser null — la vista lo gestiona
                    });
                }

                vm.SolicitudesConErrores.Add(enriquecida);
            }
            // >>> FIN NUEVO

            return View(vm);
        }

        // ============================================================
        // <<< NUEVO — POST AplicarSugerencia
        // Llamada por JS cuando el manager pulsa "Aplicar sugerencia".
        // Actualiza el campo en BD, audita el cambio y guarda feedback.
        // ============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AplicarSugerencia([FromBody] AplicarSugerenciaRequest req)
        {
            // 1) Sanidad
            if (req is null || req.IdSolicitud <= 0 || string.IsNullOrWhiteSpace(req.Campo))
                return BadRequest(new { ok = false, mensaje = "Peticion invalida" });

            // 2) Aplicar el cambio sobre la BD (a traves del DAO existente)
            var ok = await _solicitudDAO.ActualizarCampoAsync(
                req.IdSolicitud, req.IdDetalle, req.Campo, req.ValorNuevo);

            if (!ok)
                return StatusCode(500, new { ok = false, mensaje = "Error actualizando" });

            // 3) Auditoria — alimenta la futura Capa 3 del clasificador
            await _solicitudDAO.RegistrarAuditoriaAsync(new AuditoriaSolicitud
            {
                IdSolicitud = req.IdSolicitud,
                IdDetalle = req.IdDetalle,
                CampoModificado = req.Campo,
                ValorAntes = req.ValorAnterior,
                ValorDespues = req.ValorNuevo,
                Accion = "APLICAR_SUGERENCIA",
                ManagerID = ObtenerManagerActual(),
                RazonCambio = req.CodigoRegla,
            });

            // 4) Feedback — alimenta las metricas del dashboard
            await _solicitudDAO.RegistrarFeedbackAsync(new SugerenciaFeedback
            {
                IdSolicitud = req.IdSolicitud,
                Campo = req.Campo,
                ReglaViolada = req.CodigoRegla,
                ValorOriginal = req.ValorAnterior,
                ValorSugerido = req.ValorSugerido,
                ValorFinal = req.ValorNuevo,
                MetodoIA = req.MetodoIA,
                ConfianzaIA = req.ConfianzaIA,
                Resultado = req.ValorNuevo == req.ValorSugerido ? "ACEPTADA" : "EDITADA",
                ManagerID = ObtenerManagerActual(),
            });

            return Json(new { ok = true });
        }

        private int ObtenerManagerActual()
        {
            // Asumiendo que tu filtro [Autenticado] mete el id en HttpContext.Items
            // o en User.Claims. Ajustar al patron del proyecto.
            return int.Parse(User.FindFirst("ManagerID")?.Value ?? "0");
        }
        // >>> FIN NUEVO
    }

    // <<< NUEVO — DTO de entrada
    public class AplicarSugerenciaRequest
    {
        public int IdSolicitud { get; set; }
        public int? IdDetalle { get; set; }
        public string Campo { get; set; } = string.Empty;
        public string CodigoRegla { get; set; } = string.Empty;
        public string ValorAnterior { get; set; } = string.Empty;
        public string ValorSugerido { get; set; } = string.Empty;
        public string ValorNuevo { get; set; } = string.Empty;   // lo que el manager confirma
        public string? MetodoIA { get; set; }
        public double? ConfianzaIA { get; set; }
    }
    // >>> FIN NUEVO
}
