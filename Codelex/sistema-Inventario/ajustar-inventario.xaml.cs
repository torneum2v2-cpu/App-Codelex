using Codelex.AccesoDatos;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public partial class AjustarInventario : VentanaCodelex
    {
        InventarioBD inventarioBD = new InventarioBD();

        int productoActual = 0;
        int stockActual = 0;

        public AjustarInventario()
        {
            InitializeComponent();
            tituloMensajes = "Ajustar inventario";
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (string tipo in inventarioBD.tiposAjuste)
                {
                    cmbTipo.Items.Add(tipo);
                }

                cargarProductos();
                cargarAjustes();
                txtBuscar.Focus();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargarProductos()
        {
            DataTable tabla = inventarioBD.listarProductos(txtBuscar.Text);
            dgProductos.ItemsSource = tabla.DefaultView;
        }

        private void cargarAjustes()
        {
            DataTable tabla = inventarioBD.listarAjustes(productoActual);
            dgAjustes.ItemsSource = tabla.DefaultView;
        }

        private void limpiarFormulario()
        {
            cmbTipo.SelectedIndex = -1;
            txtCantidad.Text = "";
            txtMotivo.Text = "";
            lblCantidad.Text = "Cantidad *";
        }

        private void buscarTextoCambiado(object sender, TextChangedEventArgs e)
        {
            buscarConRetraso(cargarProductos);
        }

        private void productosSeleccionCambiada(object sender, SelectionChangedEventArgs e)
        {
            if (dgProductos.SelectedItem == null)
                return;

            DataRowView fila = (DataRowView)dgProductos.SelectedItem;

            productoActual = Convert.ToInt32(fila["producto_id"]);
            stockActual = Convert.ToInt32(fila["stock"]);

            lblProducto.Text = "Producto: " + fila["nombre_producto"] + "  |  Stock actual: " + stockActual;

            try
            {
                cargarAjustes();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void tipoSeleccionCambiado(object sender, SelectionChangedEventArgs e)
        {
            if (cmbTipo.SelectedItem == null)
                return;

            string tipo = inventarioBD.valorTipoAjuste("" + cmbTipo.SelectedItem);

            if (tipo == "Conteo")
                lblCantidad.Text = "Stock contado *";
            else
                lblCantidad.Text = "Cantidad a descontar *";
        }

        private void limpiarClic(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
        }

        private void guardarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string tipo = inventarioBD.valorTipoAjuste("" + cmbTipo.SelectedItem);

                int cantidad;
                string error = inventarioBD.validarAjuste(productoActual, tipo, txtCantidad.Text, txtMotivo.Text, out cantidad);
                if (error != "")
                {
                    mostrarAviso(error);
                    return;
                }

                string pregunta = "¿Registrar este ajuste? El stock del producto cambiará y el ajuste no se puede deshacer.";
                if (!preguntar(pregunta))
                    return;

                string mensaje;
                bool guardado = inventarioBD.ajustarInventario(productoActual, tipo, txtCantidad.Text, txtMotivo.Text, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    limpiarFormulario();
                    cargarProductos();
                    cargarAjustes();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

    }
}
