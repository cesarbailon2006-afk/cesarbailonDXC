namespace ProyectoExcel.Models;

/// <summary>
/// ViewModel para la pantalla de administracion de reglas.
/// Agrupa las reglas genericas (ReglasValidacion) y las de categoria
/// (ReglasCategoria) para mostrarlas en una sola pagina con pestanas.
/// </summary>
public class ReglasAdminViewModel
{
    public List<ReglaValidacion> Generales { get; set; } = new();
    public List<ReglaCategoria> Categoria { get; set; } = new();
    public List<ReglaComentario> Comentarios { get; set; } = new();
    public List<PrefijoEmpresa> Prefijos { get; set; } = new();

    /// <summary>
    /// Valores admitidos en el selector de severidad.
    /// Si la BD agrega un valor nuevo se muestra pero no se permite cambiar a el
    /// desde esta UI simple.
    /// </summary>
    public static readonly string[] SeveridadesDisponibles =
        new[] { "ERROR", "WARNING" };

    /// <summary>
    /// Paises soportados para prefijos WBS. Se sincroniza con el regex del validador
    /// y con las opciones del seed SQL.
    /// </summary>
    public static readonly string[] PaisesDisponibles = new[] { "ES", "PT" };
}
