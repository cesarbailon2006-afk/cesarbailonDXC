using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ProyectoExcel.Services
{
    /// <summary>
    /// Resultado de validación de una solicitud
    /// Separa errores bloqueantes de warnings/avisos
    /// </summary>
    public class ValidationResult
    {
        public bool EsValida { get; set; }  // true si no tiene errores bloqueantes
        public List<string> Errores { get; set; } = new List<string>();  // Errores bloqueantes
        public List<string> Warnings { get; set; } = new List<string>();  // Avisos/warnings (amarillo)

        public bool TieneWarnings => Warnings.Count > 0;
        public string ResumenErrores => string.Join("; ", Errores);
        public string ResumenWarnings => string.Join("; ", Warnings);
    }

    /// <summary>
    /// Servicio centralizado de validación de solicitudes
    /// Clasifica solicitudes como válidas, con warnings o con errores según reglas de negocio
    /// </summary>
    public class SolicitudValidationService
    {
        /// <summary>
        /// Valida una solicitud y retorna errores bloqueantes y warnings
        /// </summary>
        /// <param name="solicitud">Solicitud a validar</param>
        /// <returns>ValidationResult con errores y warnings</returns>
        public ValidationResult ValidarSolicitud(Solicitud solicitud)
        {
            var resultado = new ValidationResult { EsValida = true };

            // ===== ERRORES BLOQUEANTES =====

            // Regla bloqueante 1: Debe tener un empleado asociado válido
            if (solicitud.IdEmpleado == 0)
            {
                resultado.Errores.Add("La solicitud no tiene un empleado asociado válido.");
                resultado.EsValida = false;
            }

            // Regla bloqueante 2: Debe tener un manager asociado válido
            if (solicitud.ManagerID == 0)
            {
                resultado.Errores.Add("La solicitud no tiene un manager asociado válido.");
                resultado.EsValida = false;
            }

            // ===== WARNINGS (AMARILLO) =====

            // Warning: Current Request Status no está en APPROVED
            // NO es un error bloqueante, pero destaca en amarillo para revisión rápida
            if (string.IsNullOrWhiteSpace(solicitud.CurrentRequestStatus))
            {
                resultado.Warnings.Add("El estado de la solicitud está vacío o nulo. Se recomienda establecerlo en 'APPROVED'.");
            }
            else if (!solicitud.CurrentRequestStatus.Equals("APPROVED", StringComparison.OrdinalIgnoreCase))
            {
                resultado.Warnings.Add($"El estado de la solicitud es '{solicitud.CurrentRequestStatus}' en lugar de 'APPROVED'. Se recomienda revisar y actualizar este campo.");
            }

            return resultado;
        }

        /// <summary>
        /// Clasifica un lote de solicitudes en válidas y no válidas (solo considera errores bloqueantes)
        /// </summary>
        /// <param name="solicitudes">Lista de solicitudes a clasificar</param>
        /// <param name="solicitudesValidas">Solicitudes sin errores bloqueantes (pueden tener warnings)</param>
        /// <param name="solicitudesNoValidas">Solicitudes con errores bloqueantes</param>
        public void ClasificarSolicitudes(
            List<Solicitud> solicitudes,
            out List<Solicitud> solicitudesValidas,
            out Dictionary<Solicitud, string> solicitudesNoValidas)
        {
            solicitudesValidas = new List<Solicitud>();
            solicitudesNoValidas = new Dictionary<Solicitud, string>();

            foreach (var solicitud in solicitudes)
            {
                var validacion = ValidarSolicitud(solicitud);

                if (validacion.EsValida)  // Solo errores bloqueantes determinan validez
                {
                    solicitudesValidas.Add(solicitud);
                }
                else
                {
                    solicitudesNoValidas.Add(solicitud, validacion.ResumenErrores);
                }
            }
        }

        /// <summary>
        /// Obtiene información completa de validación incluyendo errores y warnings
        /// Útil para mostrar en UI
        /// </summary>
        public Dictionary<int, ValidationResult> ObtenerValidacionCompleta(List<Solicitud> solicitudes)
        {
            var resultado = new Dictionary<int, ValidationResult>();
            foreach (var solicitud in solicitudes)
            {
                resultado[solicitud.IdSolicitud] = ValidarSolicitud(solicitud);
            }
            return resultado;
        }
    }
}
