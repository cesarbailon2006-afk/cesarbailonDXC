using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class DetalleSolicitudDAO
    {
        public async Task InsertarAsync(DetalleSolicitud d, SqlConnection conexion)
        {
            var sql = @"INSERT INTO DetalleSolicitud
                (IdSolicitud, FechaInicio, FechaFin, HoraInicio,
                 IdCodigoDePago, AmountInHours,
                 SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours, OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
                VALUES (@idSol, @fIni, @fFin, @hIni,
                 (SELECT TOP 1 IdCodigoDePago FROM CodigosDePago WHERE Codigo = @cod),
                 @amt, @symSrc, @symAmt, @unav, @over, @create, @auto, @comments)";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idSol", d.IdSolicitud);
            cmd.Parameters.AddWithValue("@fIni", d.FechaInicio ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@fFin", d.FechaFin ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@hIni", d.HoraInicio);
            cmd.Parameters.AddWithValue("@cod", d.CodigoDePago);
            cmd.Parameters.AddWithValue("@amt", d.AmountInHours);
            cmd.Parameters.AddWithValue("@symSrc", d.SymbolicSourceType);
            cmd.Parameters.AddWithValue("@symAmt", d.SymbolicAmountType);
            cmd.Parameters.AddWithValue("@unav", d.UnavailableAmountHours);
            cmd.Parameters.AddWithValue("@over", d.OverrideShift);
            cmd.Parameters.AddWithValue("@create", d.CreateOpenShift);
            cmd.Parameters.AddWithValue("@auto", d.AutomaticApproval);
            cmd.Parameters.AddWithValue("@comments", d.CommentsNotes ?? "");

            await cmd.ExecuteNonQueryAsync();
        }
    }
}