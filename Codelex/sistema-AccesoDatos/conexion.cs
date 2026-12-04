using Microsoft.Data.SqlClient;
using System.Data;
using System.IO;
using System.Text.Json;

namespace Codelex.AccesoDatos
{
    public class Conexion
    {
        private const string CONEXION_PREDETERMINADA = "Data Source=localhost\\SQLEXPRESS;Initial Catalog=Codelex;Integrated Security=True;Encrypt=False;Connect Timeout=5";
        private const string ARCHIVO_CONFIGURACION = "config.json";
        // Orden de prioridad: 1) variable de entorno CODELEX_CONEXION, 2) config.json junto al programa, 3) la predeterminada.
        private static string cadenaConexion = leerCadenaConexion();

        /// <summary>
        /// Busca la cadena de conexión: variable de entorno, luego config.json (campo "conexion") y por último la predeterminada.
        /// </summary>
        /// <returns>Cadena de conexión a usar.</returns>
        private static string leerCadenaConexion()
        {
            string? deEntorno = Environment.GetEnvironmentVariable("CODELEX_CONEXION");
            if (!string.IsNullOrWhiteSpace(deEntorno))
                return deEntorno;
            try
            {
                string ruta = Path.Combine(AppContext.BaseDirectory, ARCHIVO_CONFIGURACION);
                if (File.Exists(ruta))
                {
                    using (JsonDocument documento = JsonDocument.Parse(File.ReadAllText(ruta)))
                    {
                        if (documento.RootElement.TryGetProperty("conexion", out JsonElement valor))
                        {
                            string? texto = valor.GetString();
                            if (!string.IsNullOrWhiteSpace(texto))
                                return texto;
                        }
                    }
                }
            }
            catch
            {
                // Si el archivo está mal escrito se usa la conexión predeterminada.
            }
            return CONEXION_PREDETERMINADA;
        }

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