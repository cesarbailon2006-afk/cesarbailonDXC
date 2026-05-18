using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de lecturas sobre solicitudes historicas ya validadas. Sirve para
    /// la pantalla "Historico" y como fuente de datos para algoritmos de
    /// extraccion (p.ej. detectar codigos WBS en comentarios pasados).
    /// </summary>
    public class HistoricoDAO
    {
        private readonly DbConnection _db;

        public HistoricoDAO(DbConnection db)
        {
            _db = db;
        }

        /// <summary>
        /// Devuelve todos los CommentsNotes DISTINTOS de solicitudes validadas
        /// (Validada = 1). Usado por el import de ProyectosCliente para escanear
        /// el corpus historico en busca de codigos WBS.
        /// </summary>
        public async Task<List<string>> ObtenerComentariosValidadosDistintosAsync()
        {
            var lista = new List<string>();
            using var con = _db.GetConnection();
            await con.OpenAsync();
            const string sql = @"
                SELECT DISTINCT d.CommentsNotes
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                WHERE s.Validada = 1
                  AND d.CommentsNotes IS NOT NULL
                  AND LEN(d.CommentsNotes) > 0;";
            using var cmd = new SqlCommand(sql, con);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                if (!reader.IsDBNull(0))
                {
                    var c = reader.GetString(0);
                    if (!string.IsNullOrWhiteSpace(c)) lista.Add(c);
                }
            }
            return lista;
        }

        public async Task<List<HistoricoViewModel>> ObtenerHistoricoFiltradoAsync(
            string fecha_desde, string fecha_hasta, string trabajador,
            string empresa, string manager, string request_subtype, // Parámetro actualizado
            string horas_minimas, string horas_maximas)
        {
            var lista = new List<HistoricoViewModel>();

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            // Consulta de SQL general adaptada a la normalización (Añadido SubtiposValidos)
            var sql = @"
                SELECT 
                    e.IdEmpleado,
                    e.NombreEmpleado,
                    e.EmployeeEmail,
                    e.CurrentEmployeePayrule,
                    m.ManagerID,
                    m.ManagerName,
                    m.ManagerEmail,
                    s.IdSolicitud,
                    sv.Codigo AS RequestSubtype, -- Traemos el texto real del subtipo
                    s.DateCreated,
                    s.DateFirstSubmitted,
                    cre.Nombre AS CurrentRequestStatus, -- Traemos el texto real
                    s.CurrentRequestStatusDate,
                    s.Validada,
                    d.FechaInicio,
                    d.FechaFin,
                    cp.Codigo AS CodigoDePago, -- Traemos el texto real
                    d.AmountInHours,
                    d.CommentsNotes
                FROM Solicitudes s
                INNER JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
                INNER JOIN Managers m ON s.ManagerID = m.ManagerID
                LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
                LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
                LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.Validada = 1 ";

            using var cmd = new SqlCommand();

            // añadimos filtros
            if (!string.IsNullOrWhiteSpace(fecha_desde) && DateTime.TryParse(fecha_desde, out DateTime fDesde))
            {
                sql += " AND d.FechaInicio >= @FechaDesde";
                cmd.Parameters.AddWithValue("@FechaDesde", fDesde);
            }
            if (!string.IsNullOrWhiteSpace(fecha_hasta) && DateTime.TryParse(fecha_hasta, out DateTime fHasta))
            {
                sql += " AND d.FechaInicio < @FechaHasta";
                cmd.Parameters.AddWithValue("@FechaHasta", fHasta.AddDays(1));
            }
            if (!string.IsNullOrWhiteSpace(trabajador))
            {
                // Como ahora es un desplegable con el nombre exacto, usamos "=" en lugar de "LIKE"
                sql += " AND e.NombreEmpleado = @Trabajador";
                cmd.Parameters.AddWithValue("@Trabajador", trabajador);
            }
            if (!string.IsNullOrWhiteSpace(empresa))
            {
                sql += " AND e.CurrentEmployeePayrule LIKE @Empresa";
                cmd.Parameters.AddWithValue("@Empresa", "%" + empresa + "%");
            }
            if (!string.IsNullOrWhiteSpace(manager))
            {
                // El manager también viene de un desplegable, podrías usar "=" en lugar de "LIKE" también
                sql += " AND m.ManagerName = @Manager";
                cmd.Parameters.AddWithValue("@Manager", manager);
            }
            if (!string.IsNullOrWhiteSpace(request_subtype)) // CORREGIDO: Usamos request_subtype
            {
                sql += " AND sv.Codigo = @RequestSubtype"; // CORREGIDO: Nombre del parámetro adaptado (opcional, pero más limpio)
                cmd.Parameters.AddWithValue("@RequestSubtype", request_subtype); // CORREGIDO: Variable correcta
            }
            if (!string.IsNullOrWhiteSpace(horas_minimas) && decimal.TryParse(horas_minimas, out decimal hMin))
            {
                sql += " AND d.AmountInHours >= @HorasMinimas";
                cmd.Parameters.AddWithValue("@HorasMinimas", hMin);
            }
            if (!string.IsNullOrWhiteSpace(horas_maximas) && decimal.TryParse(horas_maximas, out decimal hMax))
            {
                sql += " AND d.AmountInHours <= @HorasMaximas";
                cmd.Parameters.AddWithValue("@HorasMaximas", hMax);
            }

            sql += " ORDER BY s.DateFirstSubmitted DESC";

            cmd.CommandText = sql;
            cmd.Connection = conexion;

            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
                var ordNombreEmpleado = reader.GetOrdinal("NombreEmpleado");
                var ordEmployeeEmail = reader.GetOrdinal("EmployeeEmail");
                var ordCurrentEmployeePayrule = reader.GetOrdinal("CurrentEmployeePayrule");
                var ordManagerID = reader.GetOrdinal("ManagerID");
                var ordManagerName = reader.GetOrdinal("ManagerName");
                var ordManagerEmail = reader.GetOrdinal("ManagerEmail");
                var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
                var ordRequestSubtype = reader.GetOrdinal("RequestSubtype");
                var ordValidada = reader.GetOrdinal("Validada");
                var ordDateCreated = reader.GetOrdinal("DateCreated");
                var ordDateFirstSubmitted = reader.GetOrdinal("DateFirstSubmitted");

                var ordCurrentRequestStatus = reader.GetOrdinal("CurrentRequestStatus");
                var ordCurrentRequestStatusDate = reader.GetOrdinal("CurrentRequestStatusDate");

                var ordFechaInicio = reader.GetOrdinal("FechaInicio");
                var ordFechaFin = reader.GetOrdinal("FechaFin");
                var ordCodigoDePago = reader.GetOrdinal("CodigoDePago");
                var ordAmountInHours = reader.GetOrdinal("AmountInHours");
                var ordCommentsNotes = reader.GetOrdinal("CommentsNotes");

                lista.Add(new HistoricoViewModel
                {
                    // IDs y booleanos: protegidos con IsDBNull aunque deberian ser
                    // NOT NULL en BD, por si la query los trae de un LEFT JOIN o
                    // por filas viejas con datos sucios.
                    IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                    NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? "" : reader.GetString(ordNombreEmpleado),
                    EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? "" : reader.GetString(ordEmployeeEmail),
                    CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? "" : reader.GetString(ordCurrentEmployeePayrule),
                    ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                    ManagerName = reader.IsDBNull(ordManagerName) ? "" : reader.GetString(ordManagerName),
                    ManagerEmail = reader.IsDBNull(ordManagerEmail) ? "" : reader.GetString(ordManagerEmail),
                    IdSolicitud = reader.IsDBNull(ordIdSolicitud) ? 0 : reader.GetInt32(ordIdSolicitud),

                    RequestSubtype = reader.IsDBNull(ordRequestSubtype) ? "" : reader.GetString(ordRequestSubtype),

                    Validada = !reader.IsDBNull(ordValidada) && reader.GetBoolean(ordValidada),
                    DateCreated = reader.IsDBNull(ordDateCreated) ? null : reader.GetDateTime(ordDateCreated),
                    // Fechas no-nullables en el modelo: fallback a DateTime.MinValue (default)
                    // si en BD vienen NULL. Evita SqlNullValueException en GetDateTime.
                    DateFirstSubmitted = reader.IsDBNull(ordDateFirstSubmitted) ? default : reader.GetDateTime(ordDateFirstSubmitted),

                    CurrentRequestStatus = reader.IsDBNull(ordCurrentRequestStatus) ? "" : reader.GetString(ordCurrentRequestStatus),
                    CurrentRequestStatusDate = reader.IsDBNull(ordCurrentRequestStatusDate) ? default : reader.GetDateTime(ordCurrentRequestStatusDate),
                    FechaInicio = reader.IsDBNull(ordFechaInicio) ? default : reader.GetDateTime(ordFechaInicio),
                    FechaFin = reader.IsDBNull(ordFechaFin) ? default : reader.GetDateTime(ordFechaFin),

                    CodigoDePago = reader.IsDBNull(ordCodigoDePago) ? "" : reader.GetString(ordCodigoDePago),

                    AmountInHours = reader.IsDBNull(ordAmountInHours) ? null : reader.GetDecimal(ordAmountInHours),
                    CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? "" : reader.GetString(ordCommentsNotes)
                });
            }

            return lista;
        }
    }
}