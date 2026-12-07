using Codelex.AccesoDatos;
using Codelex.FacturasCotizaciones;
using System.Data;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class SeleccionarCotizacion : VentanaCodelex
    {
        Orden ordenBD = new Orden();

        string rtnCliente = "";

        public DataRowView? cotizacionElegida = null;

        public SeleccionarCotizacion(string rtn)
        {
            InitializeComponent();
            tituloMensajes = "Seleccionar cotización";
            rtnCliente = rtn;
        }

        public static DataRow? elegir(Window dueno, string rtn)
        {
            SeleccionarCotizacion ventana = new SeleccionarCotizacion(rtn);
            ventana.Owner = dueno;

            if (ventana.ShowDialog() == true && ventana.cotizacionElegida != null)
                return ventana.cotizacionElegida.Row;

            return null;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            cargarCotizaciones();
            txtBuscar.Focus();
        }

        private void cargarCotizaciones()
        {
            try
            {
                DataTable tabla = ordenBD.listarCotizaciones(txtBuscar.Text, rtnCliente);
                dgCotizaciones.ItemsSource = tabla.DefaultView;
                txtResultado.Text = "Cotizaciones vigentes (" + tabla.Rows.Count + ")";
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void elegir()
        {
            if (faltaSeleccion(dgCotizaciones.SelectedItem == null, "una cotización"))
                return;

            DataRowView fila = (DataRowView)dgCotizaciones.SelectedItem!;
            string motivo = "" + fila["motivo"];

            if (motivo != "")
            {
                mostrarAviso(motivo);
                return;
            }

            cotizacionElegida = fila;
            DialogResult = true;
        }

        private void imprimirClic(object sender, RoutedEventArgs e)
        {
            if (dgCotizaciones.SelectedItem == null)
            {
                MensajeCodelex.mostrar(this, "Imprimir cotización", "Seleccione la cotización que desea imprimir.", false);
                return;
            }

            DataRowView fila = (DataRowView)dgCotizaciones.SelectedItem;

            try
            {
                ImpresionCotizacion.imprimir(this, "" + fila["cotizacion_id"]);
            }
            catch (Exception ex)
            {
                MensajeCodelex.mostrar(this, "Imprimir cotización", ex.Message, false);
            }
        }

        private void agregarCotizacionClic(object sender, RoutedEventArgs e)
        {
            Cotizacion ventana = new Cotizacion();
            ventana.Owner = this;
            ventana.ShowDialog();

            cargarCotizaciones();
        }

        private void buscarClic(object sender, RoutedEventArgs e)
        {
            cargarCotizaciones();
        }

        private void buscarTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                cargarCotizaciones();
        }

        private void seleccionarClic(object sender, RoutedEventArgs e)
        {
            elegir();
        }

        private void cotizacionesDobleClic(object sender, MouseButtonEventArgs e)
        {
            elegir();
        }

        private void cancelarClic(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

    }
}
