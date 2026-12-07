using Codelex.AccesoDatos;
using Microsoft.Data.SqlClient;
using System.Data;

namespace Codelex.AccesoDatos
{
    class FotoPerfilBD : BaseDatos
    {
        public byte[]? obtener(int usuarioId)
        {
            SqlCommand comando = procedimiento("sp_ObtenerFotoUsuario");
            comando.Parameters.AddWithValue("@usuario_id", usuarioId);

            DataTable tabla = consultar(comando);
            if (tabla.Rows.Count == 0 || tabla.Rows[0][0] == DBNull.Value)
                return null;

            return (byte[])tabla.Rows[0][0];
        }

        public void guardar(int usuarioId, byte[]? foto)
        {
            SqlCommand comando = procedimiento("sp_GuardarFotoUsuario");
            comando.Parameters.AddWithValue("@usuario_id", usuarioId);

            SqlParameter parametro = comando.Parameters.Add("@foto", SqlDbType.VarBinary, -1);
            parametro.Value = (object?)foto ?? DBNull.Value;

            ejecutarSinRespuesta(comando);
        }
    }
}