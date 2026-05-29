using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using ProyectoExcel.Filters;
using ProyectoExcel.Models.DAO;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Controllers;

/// <summary>
/// Endpoint AJAX que sirve a la búsqueda global del header (Ctrl+K).
/// Devuelve hasta 8 resultados mezclando solicitudes, empleados y managers
/// que coincidan con la query.
/// </summary>
[Autenticado]
public class BuscarController : Controller
{
    private readonly DbConnection _db;

    public BuscarController(DbConnection db)
    {
        _db = db;
    }

    /// <summary>
    /// GET /Buscar/Sugerencias?q=foo  -> JSON con resultados ordenados.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Sugerencias(string? q)
    {
        var resultados = new List<object>();
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Json(resultados);

        var like = $"%{q.Trim()}%";

        using var conexion = _db.GetConnection();
        await conexion.OpenAsync();

        // 1. Solicitudes por ID (si la query es un numero).
        if (int.TryParse(q.Trim(), out int idSolicitud))
        {
            var sqlSol = @"SELECT s.IdSolicitud, e.NombreEmpleado, m.ManagerName
                           FROM Solicitudes s
                           INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                           INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                           WHERE s.IdSolicitud = @id LIMIT 3";
            using var cmd = new MySqlCommand(sqlSol, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                resultados.Add(new
                {
                    tipo = "Solicitud",
                    icono = "bi-file-earmark-text",
                    titulo = $"Solicitud #{rd.GetInt32(0)}",
                    subtitulo = $"{rd.GetString(1)} → {rd.GetString(2)}",
                    url = $"/SolicitudesPendientes?solicitudId={rd.GetInt32(0)}"
                });
            }
        }

        // 2. Empleados por nombre.
        var sqlEmp = @"SELECT IdEmpleado, NombreEmpleado, EmployeeEmail
                       FROM Empleados
                       WHERE NombreEmpleado LIKE @like
                       ORDER BY NombreEmpleado LIMIT 4";
        using (var cmd = new MySqlCommand(sqlEmp, conexion))
        {
            cmd.Parameters.AddWithValue("@like", like);
            using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                resultados.Add(new
                {
                    tipo = "Empleado",
                    icono = "bi-person",
                    titulo = rd.GetString(1),
                    subtitulo = $"ID {rd.GetInt32(0)} · {(rd.IsDBNull(2) ? "" : rd.GetString(2))}",
                    url = $"/SolicitudesPendientes?v_empleado={rd.GetString(1)}"
                });
            }
        }

        // 3. Managers por nombre.
        var sqlMgr = @"SELECT ManagerID, ManagerName, ManagerEmail
                       FROM Managers
                       WHERE ManagerName LIKE @like
                       ORDER BY ManagerName LIMIT 3";
        using (var cmd = new MySqlCommand(sqlMgr, conexion))
        {
            cmd.Parameters.AddWithValue("@like", like);
            using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                resultados.Add(new
                {
                    tipo = "Manager",
                    icono = "bi-person-badge",
                    titulo = rd.GetString(1),
                    subtitulo = $"ID {rd.GetInt32(0)} · {(rd.IsDBNull(2) ? "" : rd.GetString(2))}",
                    url = $"/SolicitudesPendientes?v_manager={rd.GetString(1)}"
                });
            }
        }

        return Json(resultados);
    }
}
