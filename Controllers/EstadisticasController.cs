using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    [Autenticado]
    public class EstadisticasController : Controller
    {
        private readonly EmpleadoDAO _empleadoDAO;
        private readonly EstadisticasDAO _estadisticasDAO;
        private readonly EmpresaValidaDAO _empresaDAO;

        public EstadisticasController(EmpleadoDAO empleadoDAO, EstadisticasDAO estadisticasDAO, EmpresaValidaDAO empresaDAO)
        {
            _empleadoDAO = empleadoDAO;
            _estadisticasDAO = estadisticasDAO;
            _empresaDAO = empresaDAO;
        }

        public async Task<IActionResult> Index()
        {
            var empleados = await _empleadoDAO.ObtenerTodosAsync();
            return View(empleados);
        }

        public async Task<IActionResult> Detalle(int id, DateTime? fechaDesde, DateTime? fechaHasta)
        {
            var empleado = await _empleadoDAO.ObtenerPorIdAsync(id);
            if (empleado == null) return NotFound();

            DateTime desde = fechaDesde ?? DateTime.Now.AddMonths(-6).Date;
            DateTime hasta = fechaHasta ?? DateTime.Now.Date;

            var model = new EstadisticasViewModel
            {
                Empleado = empleado,
                FechaDesde = desde,
                FechaHasta = hasta
            };

            // 1. Gráficas de barras mensuales
            model.GuardiasPorMes = await _estadisticasDAO.ObtenerEvolucionMensualAsync(id, desde, hasta, "ON_CALL");
            model.IntervencionesPorMes = await _estadisticasDAO.ObtenerEvolucionMensualAsync(id, desde, hasta, "INTERV");

            // 2. Gráficas de Empresas (IA)
            // Extraemos de base de datos
            var comentariosInterv = await _estadisticasDAO.ObtenerComentariosPorCategoriaAsync(id, desde, hasta, "INTERV");
            var comentariosGuardia = await _estadisticasDAO.ObtenerComentariosPorCategoriaAsync(id, desde, hasta, "ON_CALL");

            // Pasamos por la IA las intervenciones
            if (comentariosInterv.Any())
            {
                var empresas = await _empresaDAO.ObtenerEmpresasEnLoteAsync(comentariosInterv);
                model.IntervencionesPorEmpresa = empresas
                    .GroupBy(e => string.IsNullOrWhiteSpace(e) ? "Sin detectar" : e)
                    .ToDictionary(g => g.Key, g => g.Count());
            }

            // Pasamos por la IA las guardias
            if (comentariosGuardia.Any())
            {
                var empresas = await _empresaDAO.ObtenerEmpresasEnLoteAsync(comentariosGuardia);
                model.GuardiasPorEmpresa = empresas
                    .GroupBy(e => string.IsNullOrWhiteSpace(e) ? "Sin detectar" : e)
                    .ToDictionary(g => g.Key, g => g.Count());
            }

            return View(model);
        }
    }
}