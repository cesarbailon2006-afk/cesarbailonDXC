namespace ProyectoExcel.Models;

/// <summary>
/// Resultado de un chequeo de "reglas zombie" — reglas guardadas en BD cuyo
/// TipoValidacion no esta registrado en TipoReglaMetadata. Visibles en admin
/// pero el switch del Validador las ignora, asi que nunca disparan errores.
///
/// Causas posibles: INSERT directo en SQL, rollback de codigo sin rollback
/// de BD, divergencia entre ramas, typos en seed scripts, rename de tipos
/// sin migrar BD. La validacion anti-zombie en los endpoints Crear* cierra
/// solo la via "POST manual"; este chequeo ataca el resto.
/// </summary>
public class ReglasZombiesViewModel
{
    public List<ReglaZombieInfo> Generales { get; set; } = new();
    public List<ReglaZombieInfo> Categoria { get; set; } = new();
    public List<ReglaZombieInfo> Comentarios { get; set; } = new();

    public DateTime FechaChequeo { get; set; } = DateTime.UtcNow;

    public int Total => Generales.Count + Categoria.Count + Comentarios.Count;
    public bool HayZombies => Total > 0;
}

/// <summary>
/// Informacion minima de una regla zombie para mostrar al admin.
/// </summary>
public class ReglaZombieInfo
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string TipoValidacion { get; set; } = string.Empty;
    public string Severidad { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public bool Activa { get; set; }
}
