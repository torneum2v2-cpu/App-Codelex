using Codelex.AccesoDatos;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class RegistrarVehiculo : VentanaCodelex
    {
        Vehiculo vehiculoBD = new Vehiculo();

        public RegistrarVehiculo()
        {
            InitializeComponent();
            tituloMensajes = "Vehículos";
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
        }

        private void limpiarFormulario()
        {
            txtPlaca.Text = "";
            txtMarca.Text = "";
            txtModelo.Text = "";
            txtPlaca.Focus();
        }

        private void soloPlaca(object sender, TextCompositionEventArgs e)
        {
            if (!vehiculoBD.caracteresDePlaca(e.Text))
                e.Handled = true;
        }

        private void guardarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;

                bool guardado = vehiculoBD.insertarVehiculo(txtPlaca.Text, txtMarca.Text, txtModelo.Text, out mensaje);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    limpiarFormulario();
                }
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

    }
}
