using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class DetalleSolicitudDAO
    {
        // No inyectamos DbConnection aquí porque recibimos la conexión ya abierta desde SolicitudDAO
        public async Task InsertarAsync(DetalleSolicitud detalle, SqlConnection conexion)
        {
            // Fíjate que aquí hemos cambiado CodigoDePago por IdCodigoDePago
            var sql = @"
                INSERT INTO DetalleSolicitud 
                (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago, AmountInHours, 
                 SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours, 
                 OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes) 
                VALUES 
                (@idSol, @fIni, @fFin, @hIni, @idCod, @amount, 
                 @symSrc, @symAmt, @unav, 
                 @over, @create, @auto, @comments)";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idSol", detalle.IdSolicitud);
            cmd.Parameters.AddWithValue("@fIni", detalle.FechaInicio ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@fFin", detalle.FechaFin ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@hIni", detalle.HoraInicio ?? (object)DBNull.Value);

            // --- CAMBIO CLAVE: Pasamos el ID numérico en lugar del texto ---
            if (detalle.IdCodigoDePago.HasValue && detalle.IdCodigoDePago > 0)
                cmd.Parameters.AddWithValue("@idCod", detalle.IdCodigoDePago.Value);
            else
                cmd.Parameters.AddWithValue("@idCod", DBNull.Value);
            // ---------------------------------------------------------------

            cmd.Parameters.AddWithValue("@amount", detalle.AmountInHours);
            cmd.Parameters.AddWithValue("@symSrc", detalle.SymbolicSourceType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@symAmt", detalle.SymbolicAmountType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@unav", detalle.UnavailableAmountHours);
            cmd.Parameters.AddWithValue("@over", detalle.OverrideShift);
            cmd.Parameters.AddWithValue("@create", detalle.CreateOpenShift);
            cmd.Parameters.AddWithValue("@auto", detalle.AutomaticApproval);
            cmd.Parameters.AddWithValue("@comments", detalle.CommentsNotes ?? (object)DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }
    }
}