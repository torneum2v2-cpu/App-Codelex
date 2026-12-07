using Codelex.AccesoDatos;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace Codelex.AccesoDatos
{
    class UsuarioBD : BaseDatos
    {


        public UsuarioBD()
        {

        }

        public DataTable buscarUsuarios(string texto, string buscarPor, string filtroEstado)
        {
            object estado = DBNull.Value;
            if (filtroEstado == "ACTIVOS")
                estado = true;
            else if (filtroEstado == "INACTIVOS")
                estado = false;

            SqlCommand comando = procedimiento("sp_BuscarUsuarios");
            comando.Parameters.AddWithValue("@texto", texto);
            comando.Parameters.AddWithValue("@buscar_por", buscarPor);
            comando.Parameters.AddWithValue("@estado", estado);
            return consultar(comando);
        }

        public DataTable buscarEmpleadosSinUsuario(string texto)
        {
            SqlCommand comando = procedimiento("sp_BuscarEmpleadosSinUsuario");
            comando.Parameters.AddWithValue("@texto", texto);
            return consultar(comando);
        }

        public bool existeUsuario(string usuario, int excluirUsuarioId)
        {
            SqlCommand comando = procedimiento("sp_ExisteUsuario");
            comando.Parameters.AddWithValue("@usuario", usuario.Trim());
            comando.Parameters.AddWithValue("@excluir_usuario_id", excluirUsuarioId);

            DataTable tabla = consultar(comando);
            return Convert.ToInt32(tabla.Rows[0]["cantidad"]) > 0;
        }

        public string usuarioDisponible(string usuarioBase)
        {
            string candidato = usuarioBase;
            int numero = 2;

            while (candidato != "" && existeUsuario(candidato, 0))
            {
                candidato = usuarioBase + numero;
                numero++;
            }

            return candidato;
        }

        public bool crearUsuario(int empleadoId, string usuario, string contrasena, out string mensaje)
        {
            return guardarUsuario(true, empleadoId, usuario, contrasena, out mensaje);
        }

        public bool actualizarUsuario(int usuarioId, string usuario, string contrasena, out string mensaje)
        {
            return guardarUsuario(false, usuarioId, usuario, contrasena, out mensaje);
        }

        public bool cambiarEstadoUsuario(int usuarioId, bool activo, out string mensaje)
        {
            SqlCommand comando = procedimiento("sp_CambiarEstadoUsuario");
            comando.Parameters.AddWithValue("@usuario_id", usuarioId);
            comando.Parameters.AddWithValue("@estado_usuario", activo);

            return ejecutar(comando, out mensaje);
        }

        public string validarPermisoRol(string rol)
        {
            if (rol.ToLower().Contains("avanzado") && Sesion.Nivel != NivelAcceso.Avanzado)
                return "Solo un usuario avanzado puede crear o cambiar cuentas de administrador.";

            return "";
        }

        public string validarFormulario(int empleadoId, string correo, string usuario, string contrasena,
                                        string confirmar, string rol, bool esNuevo)
        {
            if (empleadoId == 0)
                return "Elija un empleado con el botón Buscar empleado.";

            if (esNuevo && validarCorreo(correo, true, 50) != "")
                return "El correo del empleado está vacío o no tiene un formato válido. " +
                       "Corríjalo en el módulo de Empleados antes de continuar.";

            string problema = validarAcceso(usuario, contrasena, esNuevo);
            if (problema != "")
                return problema;

            if (rol == "")
                return "El cargo del empleado no tiene acceso al sistema (solo Administrador y Supervisor).";

            problema = validarPermisoRol(rol);
            if (problema != "")
                return problema;

            if (contrasena != confirmar)
                return "Las contraseñas no coinciden.";

            return "";
        }

        public string validarAcceso(string usuario, string contrasena, bool esNuevo)
        {
            string problema = validarNombreUsuario(usuario);
            if (problema != "")
                return problema;

            if (esNuevo && contrasena == "")
                return "La contraseña es obligatoria.";

            if (contrasena != "")
                return validarContrasena(contrasena, usuario.Trim());

            return "";
        }

        private string validarUsuario(string usuario, string contrasena, bool esNuevo)
        {
            usuario = usuario.Trim();

            return validarAcceso(usuario, contrasena, esNuevo);
        }

        private string prepararContrasena(string contrasena)
        {
            if (contrasena == "")
                return "";

            return Contrasenas.hashear(contrasena);
        }

        private bool guardarUsuario(bool esNuevo, int id, string usuario, string contrasena, out string mensaje)
        {
            mensaje = validarUsuario(usuario, contrasena, esNuevo);
            if (mensaje != "")
                return false;

            SqlCommand comando;
            if (esNuevo)
            {
                comando = procedimiento("sp_InsertarUsuario");
                comando.Parameters.AddWithValue("@empleado_id", id);
            }
            else
            {
                comando = procedimiento("sp_ActualizarUsuario");
                comando.Parameters.AddWithValue("@usuario_id", id);
            }

            comando.Parameters.AddWithValue("@usuario", usuario.Trim());
            comando.Parameters.AddWithValue("@contrasena_hash", prepararContrasena(contrasena));

            return ejecutar(comando, out mensaje);
        }

    }
}