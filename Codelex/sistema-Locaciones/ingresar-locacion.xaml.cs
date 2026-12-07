using Codelex.AccesoDatos;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public partial class IngresarLocacion : VentanaCodelex
    {
        Cliente clienteBD = new Cliente();
        Locacion locacionBD = new Locacion();

        string clienteRtn = "";
        string rtnInicial = "";
        int locacionActual = 0;
        bool locacionActiva = true;

        public IngresarLocacion()
        {
            InitializeComponent();
            tituloMensajes = "Locaciones";
        }

        public IngresarLocacion(string rtn) : this()
        {
            rtnInicial = rtn;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (string tipo in locacionBD.tipos)
                {
                    cmbTipo.Items.Add(tipo);
                }

                if (rtnInicial != "")
                {
                    cardClientes.Visibility = Visibility.Collapsed;
                    cardLocaciones.Margin = new Thickness(0, 16, 0, 0);
                    Grid.SetColumnSpan(cardLocaciones, 2);
                    txtNotaCliente.Visibility = Visibility.Collapsed;

                    mostrarCliente(rtnInicial);
                    txtNombre.Focus();
                }
                else
                {
                    cargarClientes();
                    txtBuscarCliente.Focus();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargarClientes()
        {
            DataTable tabla = clienteBD.buscarClientes(txtBuscarCliente.Text.Trim(), "", "ACTIVOS");
            dgClientes.ItemsSource = tabla.DefaultView;
        }

        private void mostrarCliente(string rtn)
        {
            DataTable tabla = clienteBD.obtenerCliente(rtn);

            if (tabla.Rows.Count == 0)
            {
                aviso("No se encontró el cliente.");
                return;
            }

            DataRow fila = tabla.Rows[0];

            clienteRtn = "" + fila["identificacion_cliente"];

            txtRTN.Text = clienteRtn;
            txtEmpresa.Text = "" + fila["nombre_empresa"];
            txtContacto.Text = fila["nombre_cliente"] + " " + fila["apellido_cliente"];
            txtTelefono.Text = Validacion.formatoTelefono("" + fila["telefono_cliente"]);

            cargarLocaciones();
        }

        private void cargarLocaciones()
        {
            if (clienteRtn == "")
            {
                dgLocaciones.ItemsSource = null;
                return;
            }

            DataTable tabla = locacionBD.locacionesDeCliente(clienteRtn);
            dgLocaciones.ItemsSource = tabla.DefaultView;
        }

        private void limpiarFormulario()
        {
            locacionActual = 0;
            locacionActiva = true;
            lblTituloLocacion.Text = "Nueva locación";
            btnEstado.Visibility = Visibility.Collapsed;

            txtNombre.Text = "";
            txtDireccion.Text = "";
            cmbTipo.SelectedIndex = -1;
            dgLocaciones.SelectedItem = null;
            txtNombre.Focus();
        }

        private void locacionesSeleccionCambiada(object sender, SelectionChangedEventArgs e)
        {
            if (dgLocaciones.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)dgLocaciones.SelectedItem;

            locacionActual = Convert.ToInt32(fila["locacion_id"]);
            locacionActiva = Convert.ToBoolean(fila["estado_locacion"]);

            txtNombre.Text = "" + fila["nombre_locacion"];
            txtDireccion.Text = "" + fila["direccion"];
            cmbTipo.SelectedItem = "" + fila["tipo_locacion"];

            lblTituloLocacion.Text = "Editar locación";
            if (locacionActiva)
                btnEstado.Content = "Desactivar";
            else
                btnEstado.Content = "Activar";
            btnEstado.Visibility = Visibility.Visible;
        }

        private void cambiarEstadoClic(object sender, RoutedEventArgs e)
        {
            if (locacionActual == 0)
            {
                aviso("Seleccione una locación de la tabla.");
                return;
            }

            string accion = "activar";
            if (locacionActiva)
                accion = "desactivar";

            string pregunta = "¿Desea " + accion + " la locación " + txtNombre.Text + "?";
            if (locacionActiva)
                pregunta += "\n\nYa no aparecerá al crear cotizaciones y órdenes.";

            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool cambiado = locacionBD.cambiarEstadoLocacion(locacionActual, !locacionActiva, out mensaje);

                mostrarMensaje(cambiado, mensaje);

                if (cambiado)
                {
                    limpiarFormulario();
                    cargarLocaciones();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void buscarTextoCambiado(object sender, TextChangedEventArgs e)
        {
            buscarConRetraso(cargarClientes);
        }

        private void clientesSeleccionCambiada(object sender, SelectionChangedEventArgs e)
        {
            if (dgClientes.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)dgClientes.SelectedItem;

            try
            {
                mostrarCliente("" + fila["identificacion_cliente"]);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void limpiarClic(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
        }

        private void guardarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;

                bool guardada;
                if (locacionActual == 0)
                {
                    guardada = locacionBD.insertarLocacion(
                        clienteRtn, txtNombre.Text, "" + cmbTipo.SelectedItem, txtDireccion.Text, out mensaje);
                }
                else
                {
                    guardada = locacionBD.actualizarLocacion(
                        locacionActual, clienteRtn, txtNombre.Text, "" + cmbTipo.SelectedItem, txtDireccion.Text, out mensaje);
                }

                mostrarMensaje(guardada, mensaje);

                if (guardada)
                {
                    limpiarFormulario();
                    cargarLocaciones();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

    }
}