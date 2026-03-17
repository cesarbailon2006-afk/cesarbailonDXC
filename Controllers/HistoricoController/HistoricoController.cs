using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Models.DAO;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers.HistoricoController
{
    public class HistoricoController : Controller
    {
        private readonly HistoricoDAO _historicoDAO;

        public HistoricoController(HistoricoDAO historicoDAO)
        {
            _historicoDAO = historicoDAO;
        }

        public async Task<IActionResult> Index()
        {
            var historico = await _historicoDAO.ObtenerHistoricoAsync();
            return View(historico);
        }
    }
}
