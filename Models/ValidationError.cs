namespace ProyectoExcel.Models;

/// <summary>
/// Resultado de una regla de validacion fallida sobre una solicitud o detalle.
/// Lo emite <see cref="Services.Validador_solicitud"/> y lo consume la UI de
/// "Solicitudes pendientes" para mostrar al manager que esta mal y por que.
/// </summary>
public class ValidationError
{
    public string Codigo { get; set; }
    public string Campo { get; set; }
    public string Tabla { get; set; }
    public string Severidad { get; set; }
    public string Descripcion { get; set; }

    /// <summary>
    /// Valor concreto que disparo el error (ej. "Colas Larrayad, Victor").
    /// Lo rellena el controller al construir la tarjeta de sugerencia.
    /// Opcional: las llamadas existentes lo dejan en null.
    /// </summary>
    public string? ValorActual { get; set; }

    /// <summary>
    /// Sugerencia del Asistente IA para corregir este error. Null si:
    ///  - el asistente esta caido / timeout,
    ///  - no encontro nada con confianza suficiente,
    ///  - la regla no aplica a un catalogo (ej. errores de formato).
    /// La vista degrada con elegancia (muestra el icono de siempre).
    /// </summary>
    public SugerenciaResponse? Sugerencia { get; set; }
}
