using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    public class HistoricoController : Controller
    {
        private readonly HistoricoDAO _historicoDAO;

        public HistoricoController(HistoricoDAO historicoDAO)
        {
            _historicoDAO = historicoDAO;
        }

        public async Task<IActionResult> Index(
                    string fecha_desde,
                    string fecha_hasta,
                    string trabajador,
                    string empresa,
                    string manager,
                    string request_type,
                    string horas_minimas,
                    string horas_maximas)
                {
                    var historico = await _historicoDAO.ObtenerHistoricoAsync();

                    // Filtro por Fecha (rango)
                    if (!string.IsNullOrWhiteSpace(fecha_desde) && DateTime.TryParse(fecha_desde, out DateTime fechaDesde))
                    {
                        historico = historico.Where(h => h.FechaInicio >= fechaDesde).ToList();
                    }

                    if (!string.IsNullOrWhiteSpace(fecha_hasta) && DateTime.TryParse(fecha_hasta, out DateTime fechaHasta))
                    {
                        // Agregar un día para incluir toda la fecha hasta
                        historico = historico.Where(h => h.FechaInicio <= fechaHasta.AddDays(1)).ToList();
                    }

                    // Filtro por Trabajador
                    if (!string.IsNullOrWhiteSpace(trabajador))
                    {
                        historico = historico.Where(h => h.NombreEmpleado.Contains(trabajador, StringComparison.OrdinalIgnoreCase)).ToList();
                    }

                    // Filtro por Empresa
                    if (!string.IsNullOrWhiteSpace(empresa))
                    {
                        historico = historico.Where(h => h.CurrentEmployeePayrule.Contains(empresa, StringComparison.OrdinalIgnoreCase)).ToList();
                    }

                    // Filtro por Manager
                    if (!string.IsNullOrWhiteSpace(manager))
                    {
                        historico = historico.Where(h => h.ManagerName.Contains(manager, StringComparison.OrdinalIgnoreCase)).ToList();
                    }

                    // Filtro por Request Type
                    if (!string.IsNullOrWhiteSpace(request_type))
                    {
                        historico = historico.Where(h => h.RequestSubtype.Equals(request_type, StringComparison.OrdinalIgnoreCase)).ToList();
                    }

                    // Filtro por Horas (rango)
                    if (!string.IsNullOrWhiteSpace(horas_minimas) && decimal.TryParse(horas_minimas, out decimal horasMin))
                    {
                        historico = historico.Where(h => (h.AmountInHours ?? 0) >= horasMin).ToList();
                    }

                    if (!string.IsNullOrWhiteSpace(horas_maximas) && decimal.TryParse(horas_maximas, out decimal horasMax))
                    {
                        historico = historico.Where(h => (h.AmountInHours ?? 0) <= horasMax).ToList();
                    }

                    // Ordenar por defecto
                    historico = historico.OrderByDescending(h => h.FechaInicio).ToList();

                    // Pasar filtros a la vista para persistir en la UI
                    ViewBag.FechaDesde = fecha_desde;
                    ViewBag.FechaHasta = fecha_hasta;
                    ViewBag.Trabajador = trabajador;
                    ViewBag.Empresa = empresa;
                    ViewBag.Manager = manager;
                    ViewBag.RequestType = request_type;
                    ViewBag.HorasMinimas = horas_minimas;
                    ViewBag.HorasMaximas = horas_maximas;

                    return View(historico);
                }
    }
}
