using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Controllers
{
    /// <summary>
    /// Dashboard principal de la aplicacion. Muestra al manager logueado un
    /// resumen con KPIs agregados (total/validadas/pendientes de solicitudes,
    /// empleados, managers, reglas activas) y un feed con los ultimos eventos
    /// de <see cref="ReglaAuditoriaDAO"/>. Tambien aloja la pantalla de
    /// "BD despertando" que se muestra mientras Azure SQL Serverless resume.
    /// </summary>
    [Autenticado]
    public class HomeController : Controller
    {
        private readonly DbConnection _db;
        private readonly ReglaValidacionDAO _reglaDAO;
        private readonly ReglaCategoriaDAO _reglaCategoriaDAO;
        private readonly ReglaComentarioDAO _reglaComentarioDAO;
        private readonly ReglaAuditoriaDAO _auditoriaDAO;

        public HomeController(
            DbConnection db,
            ReglaValidacionDAO reglaDAO,
            ReglaCategoriaDAO reglaCategoriaDAO,
            ReglaComentarioDAO reglaComentarioDAO,
            ReglaAuditoriaDAO auditoriaDAO)
        {
            _db = db;
            _reglaDAO = reglaDAO;
            _reglaCategoriaDAO = reglaCategoriaDAO;
            _reglaComentarioDAO = reglaComentarioDAO;
            _auditoriaDAO = auditoriaDAO;
        }

        /// <summary>
        /// Renderiza el dashboard con todos los KPIs y la actividad reciente.
        /// Usa una unica query agrupada para los contadores principales y
        /// suma las 3 tablas de reglas para obtener "reglas activas" / "totales".
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var vm = new DashboardViewModel
            {
                ManagerName = HttpContext.Session.GetString("ManagerName") ?? "Manager"
            };

            using (var conn = _db.GetConnection())
            {
                await conn.OpenAsync();

                // Una sola query agrupada para evitar latencia de ida y vuelta.
                // MySQL: DATEADD(HOUR, -24, SYSUTCDATETIME()) -> DATE_SUB(UTC_TIMESTAMP(), INTERVAL 24 HOUR).
                const string sql = @"
                    SELECT
                        (SELECT COUNT(*) FROM Solicitudes) AS TotalSolicitudes,
                        (SELECT COUNT(*) FROM Solicitudes WHERE Validada = 1) AS SolicitudesValidadas,
                        (SELECT COUNT(*) FROM Empleados) AS TotalEmpleados,
                        (SELECT COUNT(*) FROM Managers) AS TotalManagers,
                        (SELECT COUNT(*) FROM ReglasAuditoria WHERE FechaAccion >= DATE_SUB(UTC_TIMESTAMP(), INTERVAL 24 HOUR)) AS AuditoriaUltimas24h";

                using var cmd = new MySqlCommand(sql, conn);
                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    vm.TotalSolicitudes = reader.GetInt32(0);
                    vm.SolicitudesValidadas = reader.GetInt32(1);
                    vm.TotalEmpleados = reader.GetInt32(2);
                    vm.TotalManagers = reader.GetInt32(3);
                    vm.AuditoriaUltimas24h = reader.GetInt32(4);
                }
            }

            vm.SolicitudesPendientes = Math.Max(0, vm.TotalSolicitudes - vm.SolicitudesValidadas);

            // Reglas: sumamos las 3 tablas (activas + totales).
            var generales = await _reglaDAO.ObtenerTodasAsync();
            var categoria = await _reglaCategoriaDAO.ObtenerTodasAsync();
            var comentarios = await _reglaComentarioDAO.ObtenerTodasAsync();
            vm.ReglasTotales = generales.Count + categoria.Count + comentarios.Count;
            vm.ReglasActivas = generales.Count(r => r.Activa)
                              + categoria.Count(r => r.Activa)
                              + comentarios.Count(r => r.Activa);

            vm.ActividadReciente = await _auditoriaDAO.ObtenerRecientesAsync(8);

            return View(vm);
        }

        /// <summary>
        /// Pantalla "estamos despertando la BD, espera un momento". El cliente
        /// recarga sola la pagina origen cada N segundos hasta que la BD responde.
        /// IMPORTANTE: AllowAnonymous porque puede dispararse durante el flujo
        /// de login (OnTokenValidated tambien llama al SQL via ManagerDAO).
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        public IActionResult DatabaseWakingUp(string? from)
        {
            // Solo aceptamos rutas relativas internas para evitar open redirect.
            if (string.IsNullOrWhiteSpace(from) || !Url.IsLocalUrl(from))
                from = "/";
            ViewData["RetornarA"] = from;
            return View();
        }
    }
}
