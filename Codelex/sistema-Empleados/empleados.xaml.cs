using Codelex.AccesoDatos;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public partial class Empleados : VentanaBusqueda
    {
        Empleado empleadoBD = new Empleado();

        int empleadoActual = 0;
        bool empleadoActualActivo = true;


        public Empleados()
        {
            InitializeComponent();
            tituloMensajes = "Empleados";
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 10);
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                cmbCargo.ItemsSource = empleadoBD.listarCargos().DefaultView;
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }

            limpiarFormulario();
            cargarEmpleados();
        }

        private void cargarEmpleados()
        {
            try
            {
                DataTable tabla = empleadoBD.buscarEmpleados(textoBusqueda, buscarPor, filtroEstado);
                dgEmpleados.ItemsSource = tabla.DefaultView;
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargarEnFormulario(int id)
        {
            try
            {
                DataTable tabla = empleadoBD.obtenerEmpleado(id);

                if (tabla.Rows.Count == 0)
                {
                    mostrarAviso("No se encontró el empleado.");
                    return;
                }

                DataRow fila = tabla.Rows[0];

                empleadoActual = Convert.ToInt32(fila["empleado_id"]);
                empleadoActualActivo = Convert.ToBoolean(fila["estado_empleado"]);

                if (fila["cargo_id"] == DBNull.Value)
                    cmbCargo.SelectedValue = null;
                else
                    cmbCargo.SelectedValue = fila["cargo_id"];
                txtNombre.Text = fila["nombre_empleado"].ToString();
                txtApellido.Text = fila["apellido_empleado"].ToString();
                txtIdentidad.Text = fila["identidad"].ToString();
                txtTelefono.Text = fila["telefono_empleado"].ToString();
                txtCorreo.Text = fila["correo_empleado"].ToString();
                if (fila["usuario"] == DBNull.Value)
                    txtUsuario.Text = "—";
                else
                    txtUsuario.Text = fila["usuario"].ToString();

                actualizarBotones();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargoSeleccionCambiado(object sender, SelectionChangedEventArgs e)
        {
            if (cmbCargo.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)cmbCargo.SelectedItem;
            lblRolCargo.Text = "Con este cargo el usuario entra como: " + fila["nombre_rol"];
        }

        private void limpiarFormulario()
        {
            lblRolCargo.Text = "El cargo define a qué puede entrar el usuario de este empleado.";
            empleadoActual = 0;
            empleadoActualActivo = true;

            cmbCargo.SelectedIndex = -1;
            txtNombre.Text = "";
            txtApellido.Text = "";
            txtIdentidad.Text = "";
            txtTelefono.Text = "";
            txtCorreo.Text = "";
            txtUsuario.Text = "—";

            actualizarBotones();
            cmbCargo.Focus();
        }

        private void actualizarBotones()
        {
            if (empleadoActual == 0)
            {
                btnCrear.IsEnabled = true;
                btnActualizar.IsEnabled = false;
                btnCambiarEstado.IsEnabled = false;
                btnVerReporte.IsEnabled = false;
                btnCambiarEstado.Content = "Desactivar";
                txtEstado.Text = "—";
                txtModo.Text = "Nuevo empleado: llene los datos y presione Crear.";
            }
            else
            {
                btnCrear.IsEnabled = false;
                btnActualizar.IsEnabled = true;
                btnCambiarEstado.IsEnabled = true;
                btnVerReporte.IsEnabled = true;
                txtModo.Text = "Editando empleado. Presione Actualizar para guardar.";

                if (empleadoActualActivo)
                {
                    btnCambiarEstado.Content = "Desactivar";
                    txtEstado.Text = "Activo";
                }
                else
                {
                    btnCambiarEstado.Content = "Activar";
                    txtEstado.Text = "Inactivo";
                }
            }
        }

        private int cargoSeleccionado()
        {
            if (cmbCargo.SelectedValue == null)
                return 0;

            return Convert.ToInt32(cmbCargo.SelectedValue);
        }

        private void nuevoClic(object sender, RoutedEventArgs e)
        {
            dgEmpleados.SelectedItem = null;
            limpiarFormulario();
        }

        private void crearClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;
                int nuevoId;

                bool guardado = empleadoBD.insertarEmpleado(
                    cargoSeleccionado(), txtNombre.Text, txtApellido.Text, txtIdentidad.Text,
                    txtTelefono.Text, txtCorreo.Text, out nuevoId, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    cargarEmpleados();
                    cargarEnFormulario(nuevoId);
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void actualizarClic(object sender, RoutedEventArgs e)
        {
            if (empleadoActual == 0)
                return;

            try
            {
                string mensaje;

                bool guardado = empleadoBD.actualizarEmpleado(
                    empleadoActual, cargoSeleccionado(), txtNombre.Text, txtApellido.Text, txtIdentidad.Text,
                    txtTelefono.Text, txtCorreo.Text, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                    cargarEmpleados();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cambiarEstadoClic(object sender, RoutedEventArgs e)
        {
            if (empleadoActual == 0)
                return;

            bool nuevoEstado = !empleadoActualActivo;
            string nombre = txtNombre.Text + " " + txtApellido.Text;

            string pregunta;
            if (nuevoEstado)
                pregunta = "¿Desea activar al empleado " + nombre + "?";
            else
                pregunta = "¿Desea desactivar al empleado " + nombre + "?";

            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool guardado = empleadoBD.cambiarEstadoEmpleado(empleadoActual, nuevoEstado, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    empleadoActualActivo = nuevoEstado;
                    actualizarBotones();
                    cargarEmpleados();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void verReporteClic(object sender, RoutedEventArgs e)
        {
            if (faltaSeleccion(empleadoActual == 0, "un empleado"))
                return;

            abrirReporte(empleadoActual);
        }

        private void empleadosClic(object sender, MouseButtonEventArgs e)
        {
            if (dgEmpleados.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)dgEmpleados.SelectedItem;
            cargarEnFormulario(Convert.ToInt32(fila["empleado_id"]));
        }

        private void empleadosDobleClic(object sender, MouseButtonEventArgs e)
        {
            if (dgEmpleados.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)dgEmpleados.SelectedItem;
            abrirReporte(Convert.ToInt32(fila["empleado_id"]));
        }

        private void abrirReporte(int id)
        {
            EmpleadoReporte reporte = new EmpleadoReporte(id);
            reporte.Owner = this;
            reporte.ShowDialog();
        }

        private void porNombreClic(object sender, RoutedEventArgs e)
        {
            buscar("NOMBRE");
        }

        private void porIdentidadClic(object sender, RoutedEventArgs e)
        {
            buscar("IDENTIDAD");
        }

        private void porCargoClic(object sender, RoutedEventArgs e)
        {
            buscar("CARGO");
        }

        protected override TextBox cuadroBusqueda()
        {
            return txtBuscar;
        }

        protected override void cargarRegistros()
        {
            cargarEmpleados();
        }

    }
}
