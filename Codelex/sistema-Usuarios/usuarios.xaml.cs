using Codelex.AccesoDatos;
using System.Data;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public partial class Usuarios : VentanaBusqueda
    {
        UsuarioBD usuarioBD = new UsuarioBD();

        int usuarioActual = 0;
        int empleadoActual = 0;
        bool usuarioActivo = true;
        string rolActual = "";


        public Usuarios()
        {
            InitializeComponent();
            tituloMensajes = "Usuarios";
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
            cargarUsuarios();
        }

        private void mostrarRol(string rol, string cargo)
        {
            rolActual = rol;

            if (rol == "")
                txtRol.Text = "";
            else
                txtRol.Text = rol + "  (cargo: " + cargo + ")";
        }

        private void cargarUsuarios()
        {
            try
            {
                DataTable tabla = usuarioBD.buscarUsuarios(textoBusqueda, buscarPor, filtroEstado);
                dgUsuarios.ItemsSource = tabla.DefaultView;
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void usuariosClic(object sender, MouseButtonEventArgs e)
        {
            if (dgUsuarios.SelectedItem == null)
                return;

            cargarUsuario((DataRowView)dgUsuarios.SelectedItem);
        }

        private void limpiarFormulario()
        {
            usuarioActual = 0;
            empleadoActual = 0;
            usuarioActivo = true;

            txtNombre.Text = "";
            txtApellido.Text = "";
            txtCorreo.Text = "";
            txtTelefono.Text = "";
            txtUsuario.Text = "";
            mostrarRol("", "");
            pbContrasena.Clear();
            pbConfirmar.Clear();

            actualizarBotones();
        }

        private void actualizarBotones()
        {
            bool editando = usuarioActual > 0;

            btnCrear.IsEnabled = !editando;
            btnActualizar.IsEnabled = editando;
            btnBuscarEmpleado.IsEnabled = !editando;
            btnCambiarEstado.IsEnabled = editando;

            if (usuarioActivo)
                btnCambiarEstado.Content = "Desactivar";
            else
                btnCambiarEstado.Content = "Activar";

            if (editando)
                if (usuarioActivo)
                    txtEstado.Text = "Activo";
                else
                    txtEstado.Text = "Inactivo";
            else if (empleadoActual > 0)
                txtEstado.Text = "Activo";
            else
                txtEstado.Text = "—";
        }

        private void cargarEmpleado(DataRowView fila)
        {
            usuarioActual = 0;
            usuarioActivo = true;
            empleadoActual = Convert.ToInt32(fila["empleado_id"]);

            txtNombre.Text = "" + fila["nombre_empleado"];
            txtApellido.Text = "" + fila["apellido_empleado"];
            txtCorreo.Text = "" + fila["correo_empleado"];
            txtTelefono.Text = Validacion.formatoTelefono("" + fila["telefono_empleado"]);

            string sugerido = generarUsuario(txtNombre.Text, txtApellido.Text);
            try
            {
                sugerido = usuarioBD.usuarioDisponible(sugerido);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
            txtUsuario.Text = sugerido;

            mostrarRol("" + fila["rol_cargo"], "" + fila["nombre_cargo"]);
            pbContrasena.Clear();
            pbConfirmar.Clear();

            actualizarBotones();
        }

        private void cargarUsuario(DataRowView fila)
        {
            usuarioActual = Convert.ToInt32(fila["usuario_id"]);
            empleadoActual = Convert.ToInt32(fila["empleado_id"]);
            usuarioActivo = Convert.ToBoolean(fila["estado_usuario"]);

            txtNombre.Text = "" + fila["nombre_empleado"];
            txtApellido.Text = "" + fila["apellido_empleado"];
            txtCorreo.Text = "" + fila["correo_empleado"];
            txtTelefono.Text = Validacion.formatoTelefono("" + fila["telefono_empleado"]);

            txtUsuario.Text = "" + fila["usuario"];

            mostrarRol("" + fila["rol"], "" + fila["nombre_cargo"]);

            pbContrasena.Clear();
            pbConfirmar.Clear();

            actualizarBotones();
        }

        private string generarUsuario(string nombre, string apellido)
        {
            string primerApellido = apellido.Trim();
            int espacio = primerApellido.IndexOf(' ');
            if (espacio > 0)
                primerApellido = primerApellido.Substring(0, espacio);

            string inicio = soloLetras(nombre);
            if (inicio.Length > 2)
                inicio = inicio.Substring(0, 2);

            return inicio + soloLetras(primerApellido);
        }

        private string soloLetras(string texto)
        {
            string descompuesto = texto.Normalize(NormalizationForm.FormD);
            StringBuilder resultado = new StringBuilder();

            foreach (char c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;

                if (char.IsLetter(c))
                    resultado.Append(char.ToLower(c));
            }

            return resultado.ToString();
        }

        private string validarFormulario(bool esNuevo)
        {
            return usuarioBD.validarFormulario(empleadoActual, txtCorreo.Text, txtUsuario.Text,
                pbContrasena.Password, pbConfirmar.Password, rolActual, esNuevo);
        }

        private void nuevoClic(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
            dgUsuarios.SelectedItem = null;
        }

        private void buscarEmpleadoClic(object sender, RoutedEventArgs e)
        {
            OpcionesElegir opciones = new OpcionesElegir();
            opciones.titulo = "Buscar empleado";
            opciones.subtitulo = "Elija el empleado al que le dará acceso al sistema.";
            opciones.ayudaBusqueda = "Escriba un nombre, apellido o identidad y presione Enter";
            opciones.textoResultado = "Empleados disponibles";
            opciones.nota = "Solo aparecen empleados que todavía no tienen usuario. Doble clic para elegir.";
            opciones.ancho = 820;
            opciones.buscar = usuarioBD.buscarEmpleadosSinUsuario;
            opciones.columnas.Add(new ColumnaLista("Nombre", "nombre_empleado", 1, false));
            opciones.columnas.Add(new ColumnaLista("Apellido", "apellido_empleado", 1, false));
            opciones.columnas.Add(new ColumnaLista("Identidad", "identidad", 1.2, false));
            opciones.columnas.Add(new ColumnaLista("Cargo", "nombre_cargo", 1, false));

            ElegirDeLista ventana = new ElegirDeLista(opciones);
            ventana.Owner = this;

            if (ventana.ShowDialog() == true && ventana.elegido != null)
                cargarEmpleado(ventana.elegido);
        }

        private void crearClic(object sender, RoutedEventArgs e)
        {
            string error = validarFormulario(true);
            if (error != "")
            {
                mostrarAviso(error);
                return;
            }

            try
            {
                string mensaje;

                bool guardado = usuarioBD.crearUsuario(
                    empleadoActual, txtUsuario.Text, pbContrasena.Password, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    cargarUsuarios();
                    limpiarFormulario();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void actualizarClic(object sender, RoutedEventArgs e)
        {
            if (usuarioActual == 0)
                return;

            string error = validarFormulario(false);
            if (error != "")
            {
                mostrarAviso(error);
                return;
            }

            try
            {
                string mensaje;

                bool guardado = usuarioBD.actualizarUsuario(
                    usuarioActual, txtUsuario.Text, pbContrasena.Password, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    pbContrasena.Clear();
                    pbConfirmar.Clear();
                    cargarUsuarios();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cambiarEstadoClic(object sender, RoutedEventArgs e)
        {
            if (usuarioActual == 0)
                return;

            bool nuevoEstado = !usuarioActivo;

            if (!nuevoEstado && usuarioActual == Sesion.UsuarioId)
            {
                mostrarAviso("No puedes desactivar tu propio usuario.");
                return;
            }

            string pregunta;
            if (nuevoEstado)
                pregunta = "¿Desea activar el usuario " + txtUsuario.Text + "?";
            else
                pregunta = "¿Desea desactivar el usuario " + txtUsuario.Text + "?";

            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool guardado = usuarioBD.cambiarEstadoUsuario(usuarioActual, nuevoEstado, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    usuarioActivo = nuevoEstado;
                    actualizarBotones();
                    cargarUsuarios();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void porNombreClic(object sender, RoutedEventArgs e)
        {
            buscar("NOMBRE");
        }

        private void porUsuarioClic(object sender, RoutedEventArgs e)
        {
            buscar("USUARIO");
        }

        private void porCorreoClic(object sender, RoutedEventArgs e)
        {
            buscar("CORREO");
        }

        private void porRolClic(object sender, RoutedEventArgs e)
        {
            buscar("ROL");
        }

        protected override TextBox cuadroBusqueda()
        {
            return txtBuscar;
        }

        protected override void cargarRegistros()
        {
            cargarUsuarios();
        }

    }
}