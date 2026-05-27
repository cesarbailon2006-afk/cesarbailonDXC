using MySqlConnector;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// Acceso de solo lectura a la tabla solicitudesauditoria. Lo usa el
/// controlador "Registro" para renderizar el feed cronologico de
/// validaciones, descargas y futuras correcciones manuales.
/// </summary>
public class RegistroAuditoriaDAO
{
    private readonly DbConnection _db;

    public RegistroAuditoriaDAO(DbConnection db)
    {
        _db = db;
    }

    /// <summary>
    /// Devuelve las ultimas N entradas, opcionalmente filtradas por accion,
    /// manager y rango de fechas. La consulta esta indexada (idx_fecha,
    /// idx_campo) para escalar bien.
    /// </summary>
    public async Task<List<RegistroAuditoria>> ObtenerAsync(
        string? accion = null,
        string? manager = null,
        DateTime? desde = null,
        DateTime? hasta = null,
        int limite = 500)
    {
        var resultado = new List<RegistroAuditoria>();

        using var conexion = _db.GetConnection();
        await conexion.OpenAsync();

        var sql = new StringBuilder(@"SELECT
            IdAuditoria, TablaOrigen, IdSolicitud, IdDetalle, Accion,
            CampoModificado, ValoresAntes, ValoresDespues,
            ManagerID, ManagerName, FechaAccion, RazonCambio
            FROM solicitudesauditoria WHERE 1=1");

        using var cmd = new MySqlCommand();
        cmd.Connection = conexion;

        if (!string.IsNullOrWhiteSpace(accion))
        {
            sql.Append(" AND Accion = @accion");
            cmd.Parameters.AddWithValue("@accion", accion);
        }
        if (!string.IsNullOrWhiteSpace(manager))
        {
            sql.Append(" AND ManagerName LIKE @mgr");
            cmd.Parameters.AddWithValue("@mgr", $"%{manager}%");
        }
        if (desde.HasValue)
        {
            sql.Append(" AND FechaAccion >= @desde");
            cmd.Parameters.AddWithValue("@desde", desde.Value);
        }
        if (hasta.HasValue)
        {
            sql.Append(" AND FechaAccion < @hasta");
            cmd.Parameters.AddWithValue("@hasta", hasta.Value.AddDays(1));
        }

        sql.Append(" ORDER BY FechaAccion DESC LIMIT @lim");
        cmd.Parameters.AddWithValue("@lim", limite);
        cmd.CommandText = sql.ToString();

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultado.Add(new RegistroAuditoria
            {
                IdAuditoria = reader.GetInt32(0),
                TablaOrigen = reader.IsDBNull(1) ? "" : reader.GetString(1),
                IdSolicitud = reader.GetInt32(2),
                IdDetalle = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Accion = reader.IsDBNull(4) ? "" : reader.GetString(4),
                CampoModificado = reader.IsDBNull(5) ? null : reader.GetString(5),
                ValoresAntes = reader.IsDBNull(6) ? null : reader.GetString(6),
                ValoresDespues = reader.IsDBNull(7) ? null : reader.GetString(7),
                ManagerID = reader.GetInt32(8),
                ManagerName = reader.IsDBNull(9) ? "" : reader.GetString(9),
                FechaAccion = reader.GetDateTime(10),
                RazonCambio = reader.IsDBNull(11) ? null : reader.GetString(11),
            });
        }
        return resultado;
    }

    /// <summary>
    /// Resumen para las tarjetas de la cabecera del Registro: cuantas
    /// validaciones, descargas, ediciones se han hecho hoy / esta semana.
    /// </summary>
    public async Task<Dictionary<string, int>> ObtenerResumenAsync(DateTime desde)
    {
        var resumen = new Dictionary<string, int>
        {
            ["VALIDAR"] = 0,
            ["DESCARGAR_ERRONEAS"] = 0,
            ["DESCARGAR_ERRONEAS_IA"] = 0,
            ["APLICAR_SUGERENCIA"] = 0,
            ["TOTAL"] = 0,
        };

        using var conexion = _db.GetConnection();
        await conexion.OpenAsync();

        var sql = @"SELECT Accion, COUNT(*) FROM solicitudesauditoria
                    WHERE FechaAccion >= @desde GROUP BY Accion";
        using var cmd = new MySqlCommand(sql, conexion);
        cmd.Parameters.AddWithValue("@desde", desde);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var accion = reader.GetString(0);
            var cantidad = reader.GetInt32(1);
            resumen[accion] = cantidad;
            resumen["TOTAL"] += cantidad;
        }
        return resumen;
    }
}
