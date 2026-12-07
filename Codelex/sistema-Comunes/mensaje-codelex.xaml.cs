using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Codelex
{
    public partial class MensajeCodelex : VentanaCodelex
    {
        private bool confirmado = false;

        public MensajeCodelex(string titulo, string mensaje, bool exito)
        {
            InitializeComponent();

            txtTitulo.Text = titulo;
            txtMensaje.Text = mensaje;

            if (exito)
            {
                pathCheck.Visibility = Visibility.Visible;
                pathX.Visibility = Visibility.Collapsed;
                elIcono.Stroke = (Brush)FindResource("Primary");
            }
            else
            {
                pathCheck.Visibility = Visibility.Collapsed;
                pathX.Visibility = Visibility.Visible;
                elIcono.Stroke = (Brush)FindResource("Danger");
            }
        }

        public static void mostrar(Window dueno, string titulo, string mensaje, bool exito)
        {
            MensajeCodelex ventana = new MensajeCodelex(titulo, mensaje, exito);

            if (dueno != null)
            {
                ventana.Owner = dueno;
                ventana.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                ventana.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            ventana.ShowDialog();
        }

        public static bool preguntar(Window dueno, string titulo, string pregunta)
        {
            MensajeCodelex ventana = new MensajeCodelex(titulo, pregunta, true);

            ventana.pathCheck.Visibility = Visibility.Collapsed;
            ventana.pathPregunta.Visibility = Visibility.Visible;
            ventana.btnAceptar.Visibility = Visibility.Collapsed;
            ventana.gridPregunta.Visibility = Visibility.Visible;

            if (dueno != null)
            {
                ventana.Owner = dueno;
                ventana.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                ventana.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            ventana.ShowDialog();
            return ventana.confirmado;
        }

        private void aceptarClic(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void siClic(object sender, RoutedEventArgs e)
        {
            confirmado = true;
            Close();
        }

        private void noClic(object sender, RoutedEventArgs e)
        {
            confirmado = false;
            Close();
        }
    }
}
