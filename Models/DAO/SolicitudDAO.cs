using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class SolicitudDAO
    {
        private readonly DbConnection _db;
        private readonly DetalleSolicitudDAO _detalleDAO;

        public SolicitudDAO(DbConnection db, DetalleSolicitudDAO detalleDAO)
        {
            _db = db;
            _detalleDAO = detalleDAO;
        }

        // =====================================================================
        // INSERCION MASIVA (SqlBulkCopy)
        // =====================================================================

        /// <summary>
        /// Inserta solicitudes en lote usando SqlBulkCopy + tabla temporal.
        /// Abre su propia conexion y transaccion.
        /// </summary>
        public async Task InsertarListaAsync(List<Solicitud> solicitudes)
        {
            if (solicitudes.Count == 0) return;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var transaccion = (SqlTransaction)await conexion.BeginTransactionAsync();

            try
            {
                await InsertarListaAsync(solicitudes, conexion, transaccion);
                await transaccion.CommitAsync();
            }
            catch
            {
                await transaccion.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// Inserta solicitudes en lote usando una conexion y transaccion existentes.
        /// Usado desde CargarExcelController para compartir transaccion con los demas DAOs.
        /// </summary>
        public async Task InsertarListaAsync(List<Solicitud> solicitudes, SqlConnection conexion, SqlTransaction transaccion)
        {
            if (solicitudes.Count == 0) return;

            // Resolver IdCodigoDePago desde CodigoDePagoObj antes de construir DataTables
            foreach (var s in solicitudes)
            {
                if (s.detalles != null && s.detalles.CodigoDePagoObj != null && s.detalles.CodigoDePagoObj.IdCodigoDePago > 0)
                {
                    s.detalles.IdCodigoDePago = s.detalles.CodigoDePagoObj.IdCodigoDePago;
                }
            }

            // 1. Crear tabla temporal
            var sqlCreateTemp = @"
                CREATE TABLE #TempSolicitudes (
                    IdSolicitud               INT NOT NULL,
                    IdEmpleado                INT NOT NULL,
                    ManagerID                 INT NOT NULL,
                    RequestType               NVARCHAR(200) NULL,
                    IdSubtipo                 INT NOT NULL,
                    DateCreated               DATETIME NULL,
                    DateFirstSubmitted        DATETIME NULL,
                    DaysSinceFirstSubmission  INT NOT NULL,
                    IdCurrentRequestStatus    INT NULL,
                    CurrentRequestStatusDate  DATETIME NULL,
                    CurrentRequestStatusDesc  NVARCHAR(500) NULL,
                    Validada                  BIT NOT NULL
                )";
            using (var cmd = new SqlCommand(sqlCreateTemp, conexion, transaccion))
                await cmd.ExecuteNonQueryAsync();

            // 2. BulkCopy solicitudes a la tabla temporal
            var dtSolicitudes = BuildSolicitudesDataTable(solicitudes);
            using (var bulk = new SqlBulkCopy(conexion, SqlBulkCopyOptions.Default, transaccion))
            {
                bulk.DestinationTableName = "#TempSolicitudes";
                bulk.BatchSize = 5000;
                await bulk.WriteToServerAsync(dtSolicitudes);
            }

            // 3. INSERT desde temporal a tabla real (solo filas nuevas), capturar IDs insertados
            var insertedIds = new HashSet<int>();
            var sqlMerge = @"
                INSERT INTO Solicitudes
                    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo, DateCreated,
                     DateFirstSubmitted, DaysSinceFirstSubmission, IdCurrentRequestStatus,
                     CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
                OUTPUT inserted.IdSolicitud
                SELECT t.IdSolicitud, t.IdEmpleado, t.ManagerID, t.RequestType, t.IdSubtipo, t.DateCreated,
                       t.DateFirstSubmitted, t.DaysSinceFirstSubmission, t.IdCurrentRequestStatus,
                       t.CurrentRequestStatusDate, t.CurrentRequestStatusDesc, t.Validada
                FROM #TempSolicitudes t
                WHERE NOT EXISTS (SELECT 1 FROM Solicitudes s WHERE s.IdSolicitud = t.IdSolicitud)";

            using (var cmd = new SqlCommand(sqlMerge, conexion, transaccion))
            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    insertedIds.Add(reader.GetInt32(0));
            }

            // 4. BulkCopy detalles (solo para solicitudes realmente insertadas)
            var dtDetalles = BuildDetallesDataTable(solicitudes, insertedIds);
            if (dtDetalles.Rows.Count > 0)
            {
                using var bulk = new SqlBulkCopy(conexion, SqlBulkCopyOptions.Default, transaccion);
                bulk.DestinationTableName = "DetalleSolicitud";
                bulk.BatchSize = 5000;
                // Mapear columnas explicitamente (la tabla tiene IdDetalle IDENTITY que no enviamos)
                bulk.ColumnMappings.Add("IdSolicitud", "IdSolicitud");
                bulk.ColumnMappings.Add("FechaInicio", "FechaInicio");
                bulk.ColumnMappings.Add("FechaFin", "FechaFin");
                bulk.ColumnMappings.Add("HoraInicio", "HoraInicio");
                bulk.ColumnMappings.Add("IdCodigoDePago", "IdCodigoDePago");
                bulk.ColumnMappings.Add("AmountInHours", "AmountInHours");
                bulk.ColumnMappings.Add("SymbolicSourceType", "SymbolicSourceType");
                bulk.ColumnMappings.Add("SymbolicAmountType", "SymbolicAmountType");
                bulk.ColumnMappings.Add("UnavailableAmountHours", "UnavailableAmountHours");
                bulk.ColumnMappings.Add("OverrideShift", "OverrideShift");
                bulk.ColumnMappings.Add("CreateOpenShift", "CreateOpenShift");
                bulk.ColumnMappings.Add("AutomaticApproval", "AutomaticApproval");
                bulk.ColumnMappings.Add("CommentsNotes", "CommentsNotes");
                await bulk.WriteToServerAsync(dtDetalles);
            }

            // 5. Limpiar tabla temporal
            using (var cmd = new SqlCommand("DROP TABLE #TempSolicitudes", conexion, transaccion))
                await cmd.ExecuteNonQueryAsync();
        }

        // =====================================================================
        // HELPERS: Construir DataTables para SqlBulkCopy
        // =====================================================================

        private static DataTable BuildSolicitudesDataTable(List<Solicitud> solicitudes)
        {
            var dt = new DataTable();
            dt.Columns.Add("IdSolicitud", typeof(int));
            dt.Columns.Add("IdEmpleado", typeof(int));
            dt.Columns.Add("ManagerID", typeof(int));
            dt.Columns.Add("RequestType", typeof(string));
            dt.Columns.Add("IdSubtipo", typeof(int));
            dt.Columns.Add("DateCreated", typeof(DateTime));
            dt.Columns.Add("DateFirstSubmitted", typeof(DateTime));
            dt.Columns.Add("DaysSinceFirstSubmission", typeof(int));
            dt.Columns.Add("IdCurrentRequestStatus", typeof(int));
            dt.Columns.Add("CurrentRequestStatusDate", typeof(DateTime));
            dt.Columns.Add("CurrentRequestStatusDesc", typeof(string));
            dt.Columns.Add("Validada", typeof(bool));

            foreach (var s in solicitudes)
            {
                // Resolver IdCurrentRequestStatus con la misma logica cascading del codigo original
                object idStatus;
                if (s.CurrentRequestStatusObj != null && s.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                    idStatus = s.CurrentRequestStatusObj.IdCurrentRequestStatus;
                else if (s.IdCurrentRequestStatus.HasValue)
                    idStatus = s.IdCurrentRequestStatus.Value;
                else
                    idStatus = DBNull.Value;

                dt.Rows.Add(
                    s.IdSolicitud,
                    s.IdEmpleado,
                    s.ManagerID,
                    (object?)s.RequestType ?? DBNull.Value,
                    s.SubtipoObj?.IdSubtipo ?? 0,
                    (object?)s.DateCreated ?? DBNull.Value,
                    (object?)s.DateFirstSubmitted ?? DBNull.Value,
                    s.DaysSinceFirstSubmission,
                    idStatus,
                    (object?)s.CurrentRequestStatusDate ?? DBNull.Value,
                    (object?)s.CurrentRequestStatusDesc ?? DBNull.Value,
                    s.Validada
                );
            }

            return dt;
        }

        private static DataTable BuildDetallesDataTable(List<Solicitud> solicitudes, HashSet<int> insertedIds)
        {
            var dt = new DataTable();
            dt.Columns.Add("IdSolicitud", typeof(int));
            dt.Columns.Add("FechaInicio", typeof(DateTime));
            dt.Columns.Add("FechaFin", typeof(DateTime));
            dt.Columns.Add("HoraInicio", typeof(TimeSpan));
            dt.Columns.Add("IdCodigoDePago", typeof(int));
            dt.Columns.Add("AmountInHours", typeof(decimal));
            dt.Columns.Add("SymbolicSourceType", typeof(string));
            dt.Columns.Add("SymbolicAmountType", typeof(string));
            dt.Columns.Add("UnavailableAmountHours", typeof(decimal));
            dt.Columns.Add("OverrideShift", typeof(bool));
            dt.Columns.Add("CreateOpenShift", typeof(bool));
            dt.Columns.Add("AutomaticApproval", typeof(bool));
            dt.Columns.Add("CommentsNotes", typeof(string));

            foreach (var s in solicitudes)
            {
                if (s.detalles == null || !insertedIds.Contains(s.IdSolicitud))
                    continue;

                var d = s.detalles;
                dt.Rows.Add(
                    s.IdSolicitud,
                    (object?)d.FechaInicio ?? DBNull.Value,
                    (object?)d.FechaFin ?? DBNull.Value,
                    d.HoraInicio,
                    d.IdCodigoDePago.HasValue && d.IdCodigoDePago > 0 ? d.IdCodigoDePago.Value : DBNull.Value,
                    d.AmountInHours,
                    (object?)d.SymbolicSourceType ?? DBNull.Value,
                    (object?)d.SymbolicAmountType ?? DBNull.Value,
                    d.UnavailableAmountHours,
                    d.OverrideShift,
                    d.CreateOpenShift,
                    d.AutomaticApproval,
                    (object?)d.CommentsNotes ?? DBNull.Value
                );
            }

            return dt;
        }

        // =====================================================================
        // CONSULTAS
        // =====================================================================

        public async Task<List<Solicitud>> ObtenerTodasAsync()
        {
            var solicitudes = new List<Solicitud>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT
            s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType,
            s.IdSubtipo, sv.Codigo as CodigoSubtipo,
            s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission,
            s.IdCurrentRequestStatus, cre.Nombre as CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
            s.IdSolicitudHermana,
            e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
            m.ManagerName, m.ManagerEmail,
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.HoraInicio, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.Validada = 0";

            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                solicitudes.Add(MapearSolicitud(reader));
            }
            return solicitudes;
        }

        public async Task ValidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "UPDATE Solicitudes SET Validada = 1 WHERE IdSolicitud = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarEstadoAsync(int idSolicitud, string nombreEstado)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = @"UPDATE Solicitudes
                        SET IdCurrentRequestStatus = (
                            SELECT IdCurrentRequestStatus FROM CurrentRequestStatus WHERE Nombre = @nombre
                        )
                        WHERE IdSolicitud = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            cmd.Parameters.AddWithValue("@nombre", nombreEstado);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DesvalidarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "UPDATE Solicitudes SET Validada = 0 WHERE IdSolicitud = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idSolicitud);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Solicitud> ObtenerPorIdAsync(int id)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT
            s.IdSolicitud, s.IdEmpleado, s.ManagerID, s.RequestType,
            s.IdSubtipo, sv.Codigo as CodigoSubtipo,
            s.DateCreated, s.DateFirstSubmitted, s.DaysSinceFirstSubmission,
            s.IdCurrentRequestStatus, cre.Nombre as CurrentRequestStatus, s.CurrentRequestStatusDate, s.CurrentRequestStatusDesc, s.Validada,
            s.IdSolicitudHermana,
            e.NombreEmpleado, e.EmployeeEmail, e.CurrentEmployeePayrule, e.CurrentEmployeeAccrualProfile,
            m.ManagerName, m.ManagerEmail,
            d.IdDetalle, d.FechaInicio, d.FechaFin, d.HoraInicio, d.IdCodigoDePago, cp.Codigo as CodigoDePago, d.AmountInHours, d.CommentsNotes
        FROM Solicitudes s
        LEFT JOIN Empleados e ON s.IdEmpleado = e.IdEmpleado
        LEFT JOIN Managers m ON s.ManagerID = m.ManagerID
        LEFT JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
        LEFT JOIN CurrentRequestStatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
        LEFT JOIN CodigosDePago cp ON d.IdCodigoDePago = cp.IdCodigoDePago
        LEFT JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
        WHERE s.IdSolicitud = @id";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", id);
            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapearSolicitud(reader);
            }
            return null;
        }

        // =====================================================================
        // ACTUALIZACION
        // =====================================================================

        public async Task ActualizarAsync(Solicitud solicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlSol = @"UPDATE Solicitudes
                   SET IdSubtipo = @idSubtipo,
                       DateCreated = @dCre,
                       DateFirstSubmitted = @dSub,
                       IdCurrentRequestStatus = @idStatus,
                       CurrentRequestStatusDate = @statusDate,
                       IdSolicitudHermana = @idHermana
                   WHERE IdSolicitud = @id";

            using var cmd1 = new SqlCommand(sqlSol, conexion);
            cmd1.Parameters.AddWithValue("@id", solicitud.IdSolicitud);

            if (solicitud.IdSubtipo > 0)
                cmd1.Parameters.AddWithValue("@idSubtipo", solicitud.IdSubtipo);
            else if (solicitud.SubtipoObj != null && solicitud.SubtipoObj.IdSubtipo > 0)
                cmd1.Parameters.AddWithValue("@idSubtipo", solicitud.SubtipoObj.IdSubtipo);
            else
                cmd1.Parameters.AddWithValue("@idSubtipo", DBNull.Value);

            cmd1.Parameters.AddWithValue("@dCre", solicitud.DateCreated ?? (object)DBNull.Value);
            cmd1.Parameters.AddWithValue("@dSub", solicitud.DateFirstSubmitted ?? (object)DBNull.Value);

            if (solicitud.IdCurrentRequestStatus.HasValue)
                cmd1.Parameters.AddWithValue("@idStatus", solicitud.IdCurrentRequestStatus.Value);
            else if (solicitud.CurrentRequestStatusObj != null && solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                cmd1.Parameters.AddWithValue("@idStatus", solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus);
            else
                cmd1.Parameters.AddWithValue("@idStatus", DBNull.Value);

            cmd1.Parameters.AddWithValue("@statusDate", solicitud.CurrentRequestStatusDate ?? (object)DBNull.Value);
            cmd1.Parameters.AddWithValue("@idHermana", solicitud.IdSolicitudHermana ?? (object)DBNull.Value);
            await cmd1.ExecuteNonQueryAsync();

            if (solicitud.Empleado != null)
            {
                var sqlEmp = @"UPDATE Empleados SET NombreEmpleado = @nom, EmployeeEmail = @email, CurrentEmployeePayrule = @pay WHERE IdEmpleado = @idEmp";
                using var cmd2 = new SqlCommand(sqlEmp, conexion);
                cmd2.Parameters.AddWithValue("@idEmp", solicitud.IdEmpleado);
                cmd2.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Empleado.NombreEmpleado) ? (object)DBNull.Value : solicitud.Empleado.NombreEmpleado);
                cmd2.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Empleado.EmployeeEmail) ? (object)DBNull.Value : solicitud.Empleado.EmployeeEmail);
                cmd2.Parameters.AddWithValue("@pay", string.IsNullOrEmpty(solicitud.Empleado.CurrentEmployeePayrule) ? (object)DBNull.Value : solicitud.Empleado.CurrentEmployeePayrule);
                await cmd2.ExecuteNonQueryAsync();
            }

            if (solicitud.Manager != null)
            {
                var sqlMan = @"UPDATE Managers SET ManagerName = @nom, ManagerEmail = @email WHERE ManagerID = @idMan";
                using var cmd3 = new SqlCommand(sqlMan, conexion);
                cmd3.Parameters.AddWithValue("@idMan", solicitud.ManagerID);
                cmd3.Parameters.AddWithValue("@nom", string.IsNullOrEmpty(solicitud.Manager.ManagerName) ? (object)DBNull.Value : solicitud.Manager.ManagerName);
                cmd3.Parameters.AddWithValue("@email", string.IsNullOrEmpty(solicitud.Manager.ManagerEmail) ? (object)DBNull.Value : solicitud.Manager.ManagerEmail);
                await cmd3.ExecuteNonQueryAsync();
            }

            if (solicitud.detalles != null)
            {
                var sqlDet = @"UPDATE DetalleSolicitud SET FechaInicio = @fIni, FechaFin = @fFin, HoraInicio = @hIni, IdCodigoDePago = @idCod, AmountInHours = @horas, CommentsNotes = @comentarios WHERE IdSolicitud = @idSol";
                using var cmd4 = new SqlCommand(sqlDet, conexion);
                cmd4.Parameters.AddWithValue("@idSol", solicitud.IdSolicitud);
                cmd4.Parameters.AddWithValue("@fIni", solicitud.detalles.FechaInicio ?? (object)DBNull.Value);
                cmd4.Parameters.AddWithValue("@fFin", solicitud.detalles.FechaFin ?? (object)DBNull.Value);
                cmd4.Parameters.AddWithValue("@hIni", solicitud.detalles.HoraInicio);

                if (solicitud.detalles.IdCodigoDePago.HasValue)
                    cmd4.Parameters.AddWithValue("@idCod", solicitud.detalles.IdCodigoDePago.Value);
                else if (solicitud.detalles.CodigoDePagoObj != null && solicitud.detalles.CodigoDePagoObj.IdCodigoDePago > 0)
                    cmd4.Parameters.AddWithValue("@idCod", solicitud.detalles.CodigoDePagoObj.IdCodigoDePago);
                else
                    cmd4.Parameters.AddWithValue("@idCod", DBNull.Value);

                cmd4.Parameters.AddWithValue("@horas", solicitud.detalles.AmountInHours);
                cmd4.Parameters.AddWithValue("@comentarios", string.IsNullOrEmpty(solicitud.detalles.CommentsNotes) ? (object)DBNull.Value : solicitud.detalles.CommentsNotes);
                await cmd4.ExecuteNonQueryAsync();
            }
        }

        // =====================================================================
        // INSERCION DE COPIA (split DIA/NOCHE)
        // =====================================================================

        /// <summary>
        /// Obtiene el siguiente IdSolicitud disponible (MAX + 1) para crear una copia.
        /// </summary>
        public async Task<int> ObtenerSiguienteIdSolicitudAsync()
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = "SELECT ISNULL(MAX(IdSolicitud), 0) + 1 FROM Solicitudes";
            using var cmd = new SqlCommand(sql, conexion);
            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        /// <summary>
        /// Enlaza dos solicitudes como hermanas (split DIA/NOCHE) actualizando el
        /// campo IdSolicitudHermana de cada una para apuntar a la otra.
        /// </summary>
        public async Task EnlazarHermanasAsync(int idSolicitudA, int idSolicitudB)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            var sql = @"UPDATE Solicitudes SET IdSolicitudHermana = @idB WHERE IdSolicitud = @idA;
                        UPDATE Solicitudes SET IdSolicitudHermana = @idA WHERE IdSolicitud = @idB;";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idA", idSolicitudA);
            cmd.Parameters.AddWithValue("@idB", idSolicitudB);
            await cmd.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Inserta una solicitud completa (cabecera + detalle) usada al dividir
        /// una intervencion DIA/NOCHE. Espera que solicitud.IdSolicitud sea un ID
        /// nuevo no presente en la tabla.
        /// </summary>
        public async Task InsertarCopiaAsync(Solicitud solicitud)
        {
            if (solicitud == null) return;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var transaccion = (SqlTransaction)await conexion.BeginTransactionAsync();

            try
            {
                int idSubtipo = solicitud.IdSubtipo > 0
                    ? solicitud.IdSubtipo
                    : (solicitud.SubtipoObj?.IdSubtipo ?? 0);

                var sqlSol = @"INSERT INTO Solicitudes
                    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo, DateCreated,
                     DateFirstSubmitted, DaysSinceFirstSubmission, IdCurrentRequestStatus,
                     CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada, IdSolicitudHermana)
                    VALUES
                    (@idSol, @idEmp, @idMan, @reqType, @idSub, @dCre,
                     @dSub, @days, @idStatus,
                     @statusDate, @statusDesc, @validada, @idHermana)";

                using (var cmd = new SqlCommand(sqlSol, conexion, transaccion))
                {
                    cmd.Parameters.AddWithValue("@idSol", solicitud.IdSolicitud);
                    cmd.Parameters.AddWithValue("@idEmp", solicitud.IdEmpleado);
                    cmd.Parameters.AddWithValue("@idMan", solicitud.ManagerID);
                    cmd.Parameters.AddWithValue("@reqType", (object?)solicitud.RequestType ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@idSub", idSubtipo > 0 ? idSubtipo : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@dCre", (object?)solicitud.DateCreated ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@dSub", (object?)solicitud.DateFirstSubmitted ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@days", solicitud.DaysSinceFirstSubmission);

                    if (solicitud.IdCurrentRequestStatus.HasValue)
                        cmd.Parameters.AddWithValue("@idStatus", solicitud.IdCurrentRequestStatus.Value);
                    else if (solicitud.CurrentRequestStatusObj != null && solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus > 0)
                        cmd.Parameters.AddWithValue("@idStatus", solicitud.CurrentRequestStatusObj.IdCurrentRequestStatus);
                    else
                        cmd.Parameters.AddWithValue("@idStatus", DBNull.Value);

                    cmd.Parameters.AddWithValue("@statusDate", (object?)solicitud.CurrentRequestStatusDate ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@statusDesc", (object?)solicitud.CurrentRequestStatusDesc ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@validada", solicitud.Validada);
                    cmd.Parameters.AddWithValue("@idHermana", solicitud.IdSolicitudHermana ?? (object)DBNull.Value);

                    await cmd.ExecuteNonQueryAsync();
                }

                if (solicitud.detalles != null)
                {
                    var d = solicitud.detalles;
                    var sqlDet = @"INSERT INTO DetalleSolicitud
                        (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago,
                         AmountInHours, SymbolicSourceType, SymbolicAmountType,
                         UnavailableAmountHours, OverrideShift, CreateOpenShift,
                         AutomaticApproval, CommentsNotes)
                        VALUES
                        (@idSol, @fIni, @fFin, @hIni, @idCod,
                         @horas, @symSrc, @symAmt,
                         @unav, @over, @create,
                         @auto, @comentarios)";

                    using var cmdDet = new SqlCommand(sqlDet, conexion, transaccion);
                    cmdDet.Parameters.AddWithValue("@idSol", solicitud.IdSolicitud);
                    cmdDet.Parameters.AddWithValue("@fIni", (object?)d.FechaInicio ?? DBNull.Value);
                    cmdDet.Parameters.AddWithValue("@fFin", (object?)d.FechaFin ?? DBNull.Value);
                    cmdDet.Parameters.AddWithValue("@hIni", d.HoraInicio);

                    int idCodigo = 0;
                    if (d.IdCodigoDePago.HasValue && d.IdCodigoDePago.Value > 0)
                        idCodigo = d.IdCodigoDePago.Value;
                    else if (d.CodigoDePagoObj != null && d.CodigoDePagoObj.IdCodigoDePago > 0)
                        idCodigo = d.CodigoDePagoObj.IdCodigoDePago;
                    cmdDet.Parameters.AddWithValue("@idCod", idCodigo > 0 ? idCodigo : (object)DBNull.Value);

                    cmdDet.Parameters.AddWithValue("@horas", d.AmountInHours);
                    cmdDet.Parameters.AddWithValue("@symSrc", (object?)d.SymbolicSourceType ?? DBNull.Value);
                    cmdDet.Parameters.AddWithValue("@symAmt", (object?)d.SymbolicAmountType ?? DBNull.Value);
                    cmdDet.Parameters.AddWithValue("@unav", d.UnavailableAmountHours);
                    cmdDet.Parameters.AddWithValue("@over", d.OverrideShift);
                    cmdDet.Parameters.AddWithValue("@create", d.CreateOpenShift);
                    cmdDet.Parameters.AddWithValue("@auto", d.AutomaticApproval);
                    cmdDet.Parameters.AddWithValue("@comentarios", (object?)d.CommentsNotes ?? DBNull.Value);

                    await cmdDet.ExecuteNonQueryAsync();
                }

                await transaccion.CommitAsync();
            }
            catch
            {
                await transaccion.RollbackAsync();
                throw;
            }
        }

        // =====================================================================
        // ELIMINACION
        // =====================================================================

        /// <summary>
        /// Elimina una sola solicitud y su detalle. Conservado para usos puntuales.
        /// </summary>
        public async Task EliminarSolicitudAsync(int idSolicitud)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlDetalle = "DELETE FROM DetalleSolicitud WHERE IdSolicitud = @id";
            using var cmdDetalle = new SqlCommand(sqlDetalle, conexion);
            cmdDetalle.Parameters.AddWithValue("@id", idSolicitud);
            await cmdDetalle.ExecuteNonQueryAsync();

            var sqlSolicitud = "DELETE FROM Solicitudes WHERE IdSolicitud = @id";
            using var cmdSolicitud = new SqlCommand(sqlSolicitud, conexion);
            cmdSolicitud.Parameters.AddWithValue("@id", idSolicitud);
            await cmdSolicitud.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Elimina en lote todas las solicitudes (y sus detalles) segun el estado de Validada.
        /// Usado por DescargarValidas (true) y DescargarConErrores (false).
        /// </summary>
        public async Task EliminarPorValidadaAsync(bool validada)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sqlDet = "DELETE FROM DetalleSolicitud WHERE IdSolicitud IN (SELECT IdSolicitud FROM Solicitudes WHERE Validada = @v)";
            using (var cmd = new SqlCommand(sqlDet, conexion))
            {
                cmd.Parameters.AddWithValue("@v", validada);
                await cmd.ExecuteNonQueryAsync();
            }

            var sqlSol = "DELETE FROM Solicitudes WHERE Validada = @v";
            using (var cmd = new SqlCommand(sqlSol, conexion))
            {
                cmd.Parameters.AddWithValue("@v", validada);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// Elimina en lote solicitudes por lista de IDs. Chunking automatico a 2000 parametros.
        /// </summary>
        public async Task EliminarSolicitudesAsync(List<int> ids)
        {
            if (ids.Count == 0) return;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var chunk in ids.Chunk(2000))
            {
                var paramNames = new string[chunk.Length];
                for (int i = 0; i < chunk.Length; i++)
                    paramNames[i] = $"@id{i}";
                var inClause = string.Join(",", paramNames);

                var sqlDet = $"DELETE FROM DetalleSolicitud WHERE IdSolicitud IN ({inClause})";
                using (var cmd = new SqlCommand(sqlDet, conexion))
                {
                    for (int i = 0; i < chunk.Length; i++)
                        cmd.Parameters.AddWithValue($"@id{i}", chunk[i]);
                    await cmd.ExecuteNonQueryAsync();
                }

                var sqlSol = $"DELETE FROM Solicitudes WHERE IdSolicitud IN ({inClause})";
                using (var cmd = new SqlCommand(sqlSol, conexion))
                {
                    for (int i = 0; i < chunk.Length; i++)
                        cmd.Parameters.AddWithValue($"@id{i}", chunk[i]);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        // =====================================================================
        // METODO AUXILIAR PARA MAPEAR
        // =====================================================================

        private Solicitud MapearSolicitud(SqlDataReader reader)
        {
            var ordIdSolicitud = reader.GetOrdinal("IdSolicitud");
            var ordIdEmpleado = reader.GetOrdinal("IdEmpleado");
            var ordManagerID = reader.GetOrdinal("ManagerID");
            var ordRequestType = reader.GetOrdinal("RequestType");

            var ordIdSubtipo = reader.GetOrdinal("IdSubtipo");
            var ordCodigoSubtipo = reader.GetOrdinal("CodigoSubtipo");

            var ordIdCurrentRequestStatus = reader.GetOrdinal("IdCurrentRequestStatus");
            var ordCurrentRequestStatus = reader.GetOrdinal("CurrentRequestStatus");
            var ordCurrentRequestStatusDesc = reader.GetOrdinal("CurrentRequestStatusDesc");
            var ordDateCreated = reader.GetOrdinal("DateCreated");
            var ordDateFirstSubmitted = reader.GetOrdinal("DateFirstSubmitted");
            var ordDaysSinceFirstSubmission = reader.GetOrdinal("DaysSinceFirstSubmission");
            var ordCurrentRequestStatusDate = reader.GetOrdinal("CurrentRequestStatusDate");
            var ordValidada = reader.GetOrdinal("Validada");
            var ordIdSolicitudHermana = reader.GetOrdinal("IdSolicitudHermana");
            var ordNombreEmpleado = reader.GetOrdinal("NombreEmpleado");
            var ordEmployeeEmail = reader.GetOrdinal("EmployeeEmail");
            var ordCurrentEmployeePayrule = reader.GetOrdinal("CurrentEmployeePayrule");
            var ordCurrentEmployeeAccrualProfile = reader.GetOrdinal("CurrentEmployeeAccrualProfile");
            var ordManagerName = reader.GetOrdinal("ManagerName");
            var ordManagerEmail = reader.GetOrdinal("ManagerEmail");
            var ordIdDetalle = reader.GetOrdinal("IdDetalle");
            var ordFechaInicio = reader.GetOrdinal("FechaInicio");
            var ordFechaFin = reader.GetOrdinal("FechaFin");
            var ordHoraInicio = reader.GetOrdinal("HoraInicio");
            var ordIdCodigoDePago = reader.GetOrdinal("IdCodigoDePago");
            var ordCodigoDePago = reader.GetOrdinal("CodigoDePago");
            var ordAmountInHours = reader.GetOrdinal("AmountInHours");
            var ordCommentsNotes = reader.GetOrdinal("CommentsNotes");

            return new Solicitud
            {
                IdSolicitud = reader.GetInt32(ordIdSolicitud),
                IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                RequestType = reader.IsDBNull(ordRequestType) ? null : reader.GetString(ordRequestType),

                IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                SubtipoObj = new SubtipoValido
                {
                    IdSubtipo = reader.IsDBNull(ordIdSubtipo) ? 0 : reader.GetInt32(ordIdSubtipo),
                    Codigo = reader.IsDBNull(ordCodigoSubtipo) ? null : reader.GetString(ordCodigoSubtipo)
                },

                IdCurrentRequestStatus = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : reader.GetInt32(ordIdCurrentRequestStatus),
                CurrentRequestStatusObj = reader.IsDBNull(ordIdCurrentRequestStatus) ? null : new CurrentRequestStatus
                {
                    IdCurrentRequestStatus = reader.GetInt32(ordIdCurrentRequestStatus),
                    Nombre = reader.IsDBNull(ordCurrentRequestStatus) ? null : reader.GetString(ordCurrentRequestStatus)
                },

                CurrentRequestStatusDesc = reader.IsDBNull(ordCurrentRequestStatusDesc) ? null : reader.GetString(ordCurrentRequestStatusDesc),
                DateCreated = reader.IsDBNull(ordDateCreated) ? null : reader.GetDateTime(ordDateCreated),
                DateFirstSubmitted = reader.IsDBNull(ordDateFirstSubmitted) ? null : reader.GetDateTime(ordDateFirstSubmitted),
                DaysSinceFirstSubmission = reader.IsDBNull(ordDaysSinceFirstSubmission) ? 0 : reader.GetInt32(ordDaysSinceFirstSubmission),
                CurrentRequestStatusDate = reader.IsDBNull(ordCurrentRequestStatusDate) ? null : reader.GetDateTime(ordCurrentRequestStatusDate),
                Validada = reader.IsDBNull(ordValidada) ? false : reader.GetBoolean(ordValidada),
                IdSolicitudHermana = reader.IsDBNull(ordIdSolicitudHermana) ? null : reader.GetInt32(ordIdSolicitudHermana),

                Empleado = new Empleado
                {
                    IdEmpleado = reader.IsDBNull(ordIdEmpleado) ? 0 : reader.GetInt32(ordIdEmpleado),
                    NombreEmpleado = reader.IsDBNull(ordNombreEmpleado) ? null : reader.GetString(ordNombreEmpleado),
                    EmployeeEmail = reader.IsDBNull(ordEmployeeEmail) ? null : reader.GetString(ordEmployeeEmail),
                    CurrentEmployeePayrule = reader.IsDBNull(ordCurrentEmployeePayrule) ? null : reader.GetString(ordCurrentEmployeePayrule),
                    CurrentEmployeeAccrualProfile = reader.IsDBNull(ordCurrentEmployeeAccrualProfile) ? null : reader.GetString(ordCurrentEmployeeAccrualProfile)
                },

                Manager = new Manager
                {
                    ManagerID = reader.IsDBNull(ordManagerID) ? 0 : reader.GetInt32(ordManagerID),
                    ManagerName = reader.IsDBNull(ordManagerName) ? null : reader.GetString(ordManagerName),
                    ManagerEmail = reader.IsDBNull(ordManagerEmail) ? null : reader.GetString(ordManagerEmail)
                },

                detalles = new DetalleSolicitud
                {
                    IdDetalle = reader.IsDBNull(ordIdDetalle) ? 0 : reader.GetInt32(ordIdDetalle),
                    IdSolicitud = reader.GetInt32(ordIdSolicitud),
                    FechaInicio = reader.IsDBNull(ordFechaInicio) ? null : reader.GetDateTime(ordFechaInicio),
                    FechaFin = reader.IsDBNull(ordFechaFin) ? null : reader.GetDateTime(ordFechaFin),
                    HoraInicio = reader.IsDBNull(ordHoraInicio) ? TimeSpan.Zero : reader.GetTimeSpan(ordHoraInicio),

                    IdCodigoDePago = reader.IsDBNull(ordIdCodigoDePago) ? null : reader.GetInt32(ordIdCodigoDePago),
                    CodigoDePagoObj = reader.IsDBNull(ordIdCodigoDePago) ? null : new CodigoDePago
                    {
                        IdCodigoDePago = reader.GetInt32(ordIdCodigoDePago),
                        Codigo = reader.IsDBNull(ordCodigoDePago) ? null : reader.GetString(ordCodigoDePago)
                    },

                    AmountInHours = reader.IsDBNull(ordAmountInHours) ? 0 : reader.GetDecimal(ordAmountInHours),
                    CommentsNotes = reader.IsDBNull(ordCommentsNotes) ? null : reader.GetString(ordCommentsNotes)
                }
            };
        }
    }
}
