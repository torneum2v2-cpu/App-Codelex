using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public abstract class VentanaBusqueda : VentanaCodelex
    {
        protected string textoBusqueda = "";
        protected string buscarPor = "";
        protected string filtroEstado = "TODOS";

        protected abstract TextBox cuadroBusqueda();

        protected abstract void cargarRegistros();

        protected void buscar(string criterio)
        {
            textoBusqueda = cuadroBusqueda().Text.Trim();
            buscarPor = criterio;
            cargarRegistros();
        }

        protected void mostrarTodosClic(object sender, RoutedEventArgs e)
        {
            cuadroBusqueda().Text = "";
            textoBusqueda = "";
            buscarPor = "";
            filtroEstado = "TODOS";
            cargarRegistros();
        }

        protected void activosClic(object sender, RoutedEventArgs e)
        {
            filtroEstado = "ACTIVOS";
            cargarRegistros();
        }

        protected void inactivosClic(object sender, RoutedEventArgs e)
        {
            filtroEstado = "INACTIVOS";
            cargarRegistros();
        }

        protected void buscarTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                buscar("");
        }
    }
}
