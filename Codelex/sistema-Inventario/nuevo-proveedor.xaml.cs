using Codelex.AccesoDatos;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class NuevoProveedor : VentanaCodelex
    {
        InventarioBD inventarioBD = new InventarioBD();

        public int proveedorId = 0;

        public NuevoProveedor()
        {
            InitializeComponent();
            tituloMensajes = "Inventario";
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            limpiarFormulario();
        }

        private void limpiarFormulario()
        {
            txtNombre.Text = "";
            txtTelefono.Text = "";
            txtCorreo.Text = "";
            txtNombre.Focus();
        }

        private void guardarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;
                int idNuevo;

                bool guardado = inventarioBD.insertarProveedor(txtNombre.Text, txtTelefono.Text, txtCorreo.Text,
                                                               out mensaje, out idNuevo);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    proveedorId = idNuevo;
                    Close();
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
