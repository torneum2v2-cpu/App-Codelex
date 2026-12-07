using Microsoft.Data.SqlClient;
using System.Data;

namespace Codelex.AccesoDatos
{
    class Empleado : BaseDatos
    {
        public bool existeCorreo(string correo)
        {
            if (correo.Trim() == "")
                return false;

            SqlCommand comando = procedimiento("sp_ExisteCorreoEmpleado");
            comando.Parameters.AddWithValue("@correo", correo.Trim());

            DataTable tabla = consultar(comando);
            return Convert.ToInt32(tabla.Rows[0]["cantidad"]) > 0;
        }

        public DataTable listarCargos()
        {
            return consultar(procedimiento("sp_ListarCargos"));
        }

        private string validarPermisoCargo(int cargoId)
        {
            return validarPermisoCargo(cargoId, "asignar");
        }

        private string validarPermisoCargo(int cargoId, string accion)
        {
            if (Sesion.Nivel == NivelAcceso.Avanzado)
                return "";

            foreach (DataRow fila in listarCargos().Rows)
            {
                bool esAvanzado = ("" + fila["nombre_rol"]).ToLower().Contains("avanzado");

                if (Convert.ToInt32(fila["cargo_id"]) == cargoId && esAvanzado)
                    return "Solo un usuario avanzado puede " + accion + " el cargo " + fila["nombre_cargo"] + ".";
            }

            return "";
        }

        private string validarCambioDeCargo(int empleadoId, int cargoNuevoId)
        {
            if (Sesion.Nivel == NivelAcceso.Avanzado)
                return "";

            DataTable actual = obtenerEmpleado(empleadoId);
            if (actual.Rows.Count == 0 || actual.Rows[0]["cargo_id"] == DBNull.Value)
                return validarPermisoCargo(cargoNuevoId, "asignar");

            int cargoActualId = Convert.ToInt32(actual.Rows[0]["cargo_id"]);
            if (cargoActualId == cargoNuevoId)
                return "";

            string problema = validarPermisoCargo(cargoActualId, "quitar");
            if (problema != "")
                return problema;

            return validarPermisoCargo(cargoNuevoId, "asignar");
        }

        public DataTable buscarEmpleados(string texto, string buscarPor, string filtroEstado)
        {
            object estado = DBNull.Value;
            if (filtroEstado == "ACTIVOS")
                estado = true;
            else if (filtroEstado == "INACTIVOS")
                estado = false;

            SqlCommand comando = procedimiento("sp_BuscarEmpleados");
            comando.Parameters.AddWithValue("@texto", texto);
            comando.Parameters.AddWithValue("@buscar_por", buscarPor);
            comando.Parameters.AddWithValue("@estado", estado);
            return consultar(comando);
        }

        public DataTable obtenerEmpleado(int empleadoId)
        {
            SqlCommand comando = procedimiento("sp_ObtenerEmpleado");
            comando.Parameters.AddWithValue("@empleado_id", empleadoId);
            return consultar(comando);
        }

        public DataTable asistenciasPorEmpleado(int empleadoId, DateTime desde, DateTime hasta)
        {
            return consultarPorRango("sp_AsistenciasPorEmpleado", empleadoId, desde, hasta);
        }

        public DataTable ordenesPorEmpleado(int empleadoId, DateTime desde, DateTime hasta)
        {
            return consultarPorRango("sp_OrdenesPorEmpleado", empleadoId, desde, hasta);
        }

        public bool insertarEmpleado(int cargoId, string nombre, string apellido, string identidad,
                                     string telefono, string correo,
                                     out int empleadoId, out string mensaje)
        {
            empleadoId = 0;
            mensaje = validarEmpleado(cargoId, nombre, apellido, identidad, telefono, correo);
            if (mensaje == "")
                mensaje = validarPermisoCargo(cargoId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_InsertarEmpleado");
            agregarParametrosEmpleado(comando, cargoId, nombre, apellido, identidad, telefono, correo);

            SqlParameter id = new SqlParameter("@empleado_id", SqlDbType.Int);
            id.Direction = ParameterDirection.Output;
            comando.Parameters.Add(id);

            bool guardado = ejecutar(comando, out mensaje);
            if (guardado && id.Value != DBNull.Value)
                empleadoId = Convert.ToInt32(id.Value);
            return guardado;
        }

        public bool actualizarEmpleado(int empleadoId, int cargoId, string nombre, string apellido, string identidad,
                                       string telefono, string correo, out string mensaje)
        {
            mensaje = validarEmpleado(cargoId, nombre, apellido, identidad, telefono, correo);
            if (mensaje == "")
                mensaje = validarCambioDeCargo(empleadoId, cargoId);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_ActualizarEmpleado");
            comando.Parameters.AddWithValue("@empleado_id", empleadoId);
            agregarParametrosEmpleado(comando, cargoId, nombre, apellido, identidad, telefono, correo);

            return ejecutar(comando, out mensaje);
        }

        public bool cambiarEstadoEmpleado(int empleadoId, bool activo, out string mensaje)
        {
            SqlCommand comando = procedimiento("sp_CambiarEstadoEmpleado");
            comando.Parameters.AddWithValue("@empleado_id", empleadoId);
            comando.Parameters.AddWithValue("@estado_empleado", activo);

            return ejecutar(comando, out mensaje);
        }

        private string validarEmpleado(int cargoId, string nombre, string apellido, string identidad,
                                       string telefono, string correo)
        {
            identidad = Cliente.limpiarNumero(identidad);
            telefono = telefono.Trim();
            correo = correo.Trim();

            if (cargoId <= 0)
                return "Seleccione el cargo del empleado.";

            string problema = primerError(
                validarNombrePersona(nombre, "El nombre", true, 30),
                validarNombrePersona(apellido, "El apellido", true, 30));
            if (problema != "")
                return problema;

            if (identidad == "")
                return "La identidad es obligatoria.";

            return primerError(
                validarIdentidad(identidad, true),
                validarTelefono(telefono, false),
                validarCorreo(correo, false, 50));
        }

        private void agregarParametrosEmpleado(SqlCommand comando, int cargoId, string nombre, string apellido,
                                               string identidad, string telefono, string correo)
        {
            comando.Parameters.AddWithValue("@cargo_id", cargoId);
            comando.Parameters.AddWithValue("@nombre_empleado", nombre.Trim());
            comando.Parameters.AddWithValue("@apellido_empleado", apellido.Trim());
            comando.Parameters.AddWithValue("@identidad", Cliente.limpiarNumero(identidad));
            comando.Parameters.AddWithValue("@telefono_empleado", normalizarTelefono(telefono));
            comando.Parameters.AddWithValue("@correo_empleado", correo.Trim());
        }

        private DataTable consultarPorRango(string nombreProcedimiento, int empleadoId, DateTime desde, DateTime hasta)
        {
            SqlCommand comando = procedimiento(nombreProcedimiento);
            comando.Parameters.AddWithValue("@empleado_id", empleadoId);
            comando.Parameters.Add("@desde", SqlDbType.Date).Value = desde.Date;
            comando.Parameters.Add("@hasta", SqlDbType.Date).Value = hasta.Date;
            return consultar(comando);
        }
    }
}
