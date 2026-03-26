using ProyectoExcel.Models;
using ProyectoExcel.Models.DAO;
using ProyectoExcel.Services.RequestSubtype;
using System.Text.RegularExpressions;

namespace ProyectoExcel.Services;

public class Validador_solicitud
{
    private readonly EmpresaValidaDAO _empresaDAO;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> StatusValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "submitted", "approved", "retract", "pending", "rejected", "cancelled"
    };

    public Validador_solicitud(EmpresaValidaDAO empresaDAO)
    {
        _empresaDAO = empresaDAO;
    }

    public async Task<List<ValidationError>> ValidarAsync(Solicitud s)
    {
        var errores = new List<ValidationError>();

        // Reglas de campos obligatorios

        
        // Reglas de Comments/Notes

        // CMT-001: CommentsNotes - NULL o vacío
        if (string.IsNullOrWhiteSpace(s.detalles?.CommentsNotes))
        {
            errores.Add(new ValidationError
            {
                Codigo = "CMT-001", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                Severidad = "ERROR", Descripcion = "Comments/Notes es obligatorio"
            });
        }
        else
        {
            var palabras = s.detalles.CommentsNotes
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            var codigoEncontrado = palabras
                .FirstOrDefault(p => p.StartsWith("ES1-", StringComparison.OrdinalIgnoreCase)
                                  || p.StartsWith("PT1", StringComparison.OrdinalIgnoreCase));

            // CMT-002: No contiene código válido (ES1-... o PT1...)
            if (codigoEncontrado == null)
            {
                errores.Add(new ValidationError
                {
                    Codigo = "CMT-002", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                    Severidad = "ERROR",
                    Descripcion = "Comments/Notes debe contener un código válido que empiece por ES1- o PT1"
                });
            }
            else
            {
                // Detectar empresa de la base de datos (dbo.EmpresasValidas)
                var empresaEncontrada = await _empresaDAO.ObtenerEmpresaEncontradaAsync(s.detalles.CommentsNotes);

                // CMT-003: No se detecta empresa de la lista maestra
                if (empresaEncontrada == null)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-003", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "WARNING",
                        Descripcion = "Comments/Notes no contiene una empresa reconocida de la lista."
                    });
                }

                // Contar palabras descriptivas: excluir código y nombre de empresa
                var textoLimpio = s.detalles.CommentsNotes;
                textoLimpio = textoLimpio.Replace(codigoEncontrado, "", StringComparison.OrdinalIgnoreCase);

                if (empresaEncontrada != null)
                {
                    var idx = textoLimpio.IndexOf(empresaEncontrada, StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                        textoLimpio = textoLimpio.Remove(idx, empresaEncontrada.Length);
                }

                var palabrasComentario = textoLimpio
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p.Any(char.IsLetterOrDigit))
                    .ToArray();

                // CMT-004: Sin comentario descriptivo (solo código + empresa)
                if (palabrasComentario.Length == 0)
                {
                    errores.Add(new ValidationError
                    {
                        Codigo = "CMT-004", Campo = "CommentsNotes", Tabla = "DetalleSolicitud",
                        Severidad = "WARNING",
                        Descripcion = "Comments/Notes no contiene comentario descriptivo además del código y empresa"
                    });
                }
            }
        }

        return errores;
    }
}
