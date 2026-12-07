using Microsoft.Data.SqlClient;
using System.Data;

namespace Codelex.AccesoDatos
{
    class GestionOrdenesBD : BaseDatos
    {
        public DataTable listarOrdenes()
        {
            SqlCommand comando = procedimiento("sp_ListarOrdenesGestion");

            if (!Sesion.esAdministrador())
                comando.Parameters.AddWithValue("@supervisor_id", Sesion.EmpleadoId);

            return consultar(comando);
        }

        public DataTable obtenerDetalle(string ordenId)
        {
            SqlCommand comando = procedimiento("sp_DetalleOrdenGestion");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            DataTable detalle = consultar(comando);

            if (detalle.Rows.Count > 0 && !Sesion.puedeGestionarOrden(Convert.ToInt32(detalle.Rows[0]["supervisor_id"])))
                return detalle.Clone();

            return detalle;
        }

        public List<string> estadosSiguientes(string estadoActual)
        {
            List<string> siguientes = new List<string>();

            if (estadoActual == "Pendiente")
            {
                siguientes.Add("En proceso");
                siguientes.Add("Cancelada");
            }
            else if (estadoActual == "En proceso")
            {
                siguientes.Add("Completada");
                siguientes.Add("Cancelada");
            }

            return siguientes;
        }

        public string validarAcceso(string ordenId)
        {
            if (ordenId.Trim() == "")
                return "Seleccione una orden.";

            if (obtenerDetalle(ordenId).Rows.Count == 0)
                return "No tiene permiso para gestionar la orden " + ordenId + " o la orden ya no existe.";

            return "";
        }

        public DataTable listarDetalle(string ordenId)
        {
            SqlCommand comando = procedimiento("sp_ListasOrdenGestion");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            return consultar(comando);
        }

        public DataTable listarActividades(string ordenId)
        {
            SqlCommand comando = procedimiento("sp_ListarActividadesPorOrden");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            return consultar(comando);
        }

        public bool marcarActividad(string ordenId, int actividadId, bool hecha, out string mensaje)
        {
            if (ordenId.Trim() == "" || actividadId <= 0)
            {
                mensaje = "Seleccione una actividad.";
                return false;
            }

            mensaje = validarAcceso(ordenId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_MarcarActividadOrden");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            comando.Parameters.AddWithValue("@actividad_id", actividadId);
            comando.Parameters.AddWithValue("@estado", hecha);

            return ejecutar(comando, out mensaje);
        }

        public int contarRevisadas(DataTable actividades)
        {
            int revisadas = 0;

            foreach (DataRow fila in actividades.Rows)
            {
                if (Convert.ToBoolean(fila["estado"]))
                    revisadas++;
            }

            return revisadas;
        }

        public string validarControl(DataTable actividades, string nota)
        {
            if (actividades.Rows.Count == 0)
                return "La orden no tiene actividades para revisar.";

            int pendientes = actividades.Rows.Count - contarRevisadas(actividades);
            if (pendientes > 0)
                return "Faltan " + pendientes + " actividades por revisar. La orden sigue en proceso.";

            return revisarLargo(nota, "La nota del control", 0, 200);
        }

        public bool completarConControl(string ordenId, DataTable actividades, string nota, out string mensaje)
        {
            mensaje = validarControl(actividades, nota);
            if (mensaje != "")
                return false;

            mensaje = validarAcceso(ordenId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_CompletarOrdenConControl");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            comando.Parameters.AddWithValue("@nota", nota.Trim());

            return ejecutar(comando, out mensaje);
        }

        public bool registrarConformidad(string ordenId, bool conforme, out string mensaje)
        {
            if (ordenId.Trim() == "")
            {
                mensaje = "Seleccione una orden.";
                return false;
            }

            mensaje = validarAcceso(ordenId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_RegistrarConformidadOrden");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            comando.Parameters.AddWithValue("@conformidad", conforme);

            return ejecutar(comando, out mensaje);
        }

        public bool cambiarEstado(string ordenId, int estadoId, out string mensaje)
        {
            if (ordenId.Trim() == "")
            {
                mensaje = "Seleccione una orden.";
                return false;
            }
            if (estadoId <= 0)
            {
                mensaje = "Seleccione el estado.";
                return false;
            }

            mensaje = validarAcceso(ordenId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_CambiarEstadoOrden");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            comando.Parameters.AddWithValue("@estado_orden_id", estadoId);

            return ejecutar(comando, out mensaje);
        }
    }
}