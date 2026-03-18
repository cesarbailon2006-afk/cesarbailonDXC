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

        public async Task<IActionResult> Index(string ordenar)
        {
            var historico = await _historicoDAO.ObtenerHistoricoAsync();

            historico = ordenar switch
            {
                "fecha_inicio_asc" => historico.OrderBy(h => h.FechaInicio).ToList(),
                "fecha_inicio_desc" => historico.OrderByDescending(h => h.FechaInicio).ToList(),
                "fecha_fin_asc" => historico.OrderBy(h => h.FechaFin).ToList(),
                "fecha_fin_desc" => historico.OrderByDescending(h => h.FechaFin).ToList(),
                "nombre_asc" => historico.OrderBy(h => h.NombreEmpleado).ToList(),
                "nombre_desc" => historico.OrderByDescending(h => h.NombreEmpleado).ToList(),
                "subtype_asc" => historico.OrderBy(h => h.RequestSubtype).ToList(),
                "subtype_desc" => historico.OrderByDescending(h => h.RequestSubtype).ToList(),
                "horas_asc" => historico.OrderBy(h => h.AmountInHours ?? 0).ToList(),
                "horas_desc" => historico.OrderByDescending(h => h.AmountInHours ?? 0).ToList(),
                _ => historico
            };

            ViewBag.OrdenActual = ordenar;
            return View(historico);
        }
    }
}
