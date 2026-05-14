using System.Collections.Generic;
using System.Linq;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// View model para el arbol de clientes en Estadisticas > Por Cliente.
    ///
    /// Jerarquia: Empresa -> Prefijo (alfa) -> Proyecto (codigo completo).
    /// Si una empresa solo tiene un prefijo y ese prefijo solo tiene un
    /// proyecto, la vista puede colapsar visualmente, pero la estructura
    /// siempre se construye con los tres niveles para coherencia.
    /// </summary>
    public class ArbolClienteViewModel
    {
        public List<EmpresaNodo> Empresas { get; set; } = new();

        /// <summary>Total de proyectos en el arbol (sumando todas las hojas).</summary>
        public int TotalProyectos => Empresas.Sum(e => e.TotalProyectos);

        /// <summary>Total de proyectos activos.</summary>
        public int TotalProyectosActivos => Empresas.Sum(e => e.TotalProyectosActivos);
    }

    public class EmpresaNodo
    {
        public int? IdEmpresa { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public List<PrefijoNodo> Prefijos { get; set; } = new();
        public int TotalProyectos => Prefijos.Sum(p => p.Proyectos.Count);
        public int TotalProyectosActivos => Prefijos.Sum(p => p.Proyectos.Count(pr => pr.Activo));

        /// <summary>Slug seguro para usar como id HTML del collapse.</summary>
        public string Slug => System.Text.RegularExpressions.Regex.Replace(
            (Nombre ?? string.Empty).ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
    }

    public class PrefijoNodo
    {
        public int IdPrefijo { get; set; }
        public string Prefijo { get; set; } = string.Empty;
        public string Pais { get; set; } = "ES";
        public List<ProyectoCliente> Proyectos { get; set; } = new();
    }
}
