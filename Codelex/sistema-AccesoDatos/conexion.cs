using Microsoft.Data.SqlClient;
using System.Data;

namespace Codelex.AccesoDatos
{
    public class Conexion
    {
        private const string CONEXION_PREDETERMINADA = "Data Source=localhost\\SQLEXPRESS;Initial Catalog=CodelexCajaNegra;Integrated Security=True;Encrypt=False;Connect Timeout=5";
        private static string cadenaConexion = Environment.GetEnvironmentVariable("CODELEX_CONEXION") ?? CONEXION_PREDETERMINADA;

        /// <summary>
        /// Obtiene conexión.
        /// </summary>
        /// <returns>Resultado de tipo SqlConnection.</returns>
        public static SqlConnection obtenerConexion()
        {
            SqlConnection conexion = new SqlConnection(cadenaConexion);
            try
            {
                conexion.Open();

                if (Sesion.UsuarioId > 0)
                {
                    SqlCommand contexto = new SqlCommand("sp_set_session_context", conexion);
                    contexto.CommandType = CommandType.StoredProcedure;
                    contexto.Parameters.AddWithValue("@key", "usuario_id");
                    contexto.Parameters.AddWithValue("@value", Sesion.UsuarioId);
                    contexto.ExecuteNonQuery();
                }

                return conexion;
            }
            catch (Exception ex)
            {
                conexion.Dispose();
                throw new Exception("No se pudo conectar a la base de datos. Verifica que el servidor esté encendido y que tengas conexión.\n\nDetalle: " + ex.Message, ex);
            }
        }
    }
}