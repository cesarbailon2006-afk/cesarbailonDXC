using Microsoft.AspNetCore.Mvc;
using ProyectoExcel.Filters;
using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers
{
    [Autenticado]
    public class EstadisticasController : Controller
    {
        private readonly EmpleadoDAO _empleadoDAO;
        private readonly EstadisticasDAO _estadisticasDAO;
        private readonly EmpresaValidaDAO _empresaDAO; // Lo usamos para escanear los comentarios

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

            // 1. Gráficas separadas por mes
            model.GuardiasPorMes = await _estadisticasDAO.ObtenerEvolucionMensualAsync(id, desde, hasta, "ON_CALL");
            model.IntervencionesPorMes = await _estadisticasDAO.ObtenerEvolucionMensualAsync(id, desde, hasta, "INTERVENCION");

            // 2. Rosco de Empresas: Procesar en memoria los comentarios de las intervenciones
            var comentariosIntervenciones = await _estadisticasDAO.ObtenerComentariosIntervencionesAsync(id, desde, hasta);
            var conteoEmpresas = new Dictionary<string, int>();

            foreach (var comentario in comentariosIntervenciones)
            {
                // Buscamos si el comentario contiene alguna empresa válida
                var empresaDetectada = await _empresaDAO.ObtenerEmpresaEncontradaAsync(comentario);
                var etiquetaEmpresa = string.IsNullOrEmpty(empresaDetectada) ? "Sin detectar" : empresaDetectada;

                if (!conteoEmpresas.ContainsKey(etiquetaEmpresa))
                    conteoEmpresas[etiquetaEmpresa] = 0;

                conteoEmpresas[etiquetaEmpresa]++;
            }

            model.IntervencionesPorEmpresa = conteoEmpresas;

            return View(model);
        }
    }
}