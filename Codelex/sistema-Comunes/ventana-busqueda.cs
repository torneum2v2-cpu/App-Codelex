using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    /// <summary>
    /// Ventana base para las pantallas de gestión con búsqueda y filtro de estado (clientes, empleados, usuarios, vehículos):
    /// reúne los botones Mostrar todos, Activos, Inactivos, Enter y las búsquedas por criterio. Cada pantalla solo
    /// dice cuál es su cuadro de búsqueda y cómo recarga su tabla.
    /// </summary>
    public abstract class VentanaBusqueda : VentanaCodelex
    {
        protected string textoBusqueda = "";
        protected string buscarPor = "";
        protected string filtroEstado = "TODOS";

        /// <summary>
        /// Cuadro de texto donde el usuario escribe lo que busca.
        /// </summary>
        /// <returns>El cuadro de búsqueda de la pantalla.</returns>
        protected abstract TextBox cuadroBusqueda();

        /// <summary>
        /// Vuelve a cargar la tabla de la pantalla con el texto, el criterio y el filtro de estado actuales.
        /// </summary>
        protected abstract void cargarRegistros();

        /// <summary>
        /// Busca el texto escrito por un criterio (por ejemplo NOMBRE o RTN); con criterio vacío busca en todo.
        /// </summary>
        /// <param name="criterio">Campo por el que se busca, o texto vacío para buscar en todos.</param>
        protected void buscar(string criterio)
        {
            textoBusqueda = cuadroBusqueda().Text.Trim();
            buscarPor = criterio;
            cargarRegistros();
        }

        /// <summary>
        /// Quita la búsqueda y los filtros y muestra todos los registros.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void mostrarTodosClic(object sender, RoutedEventArgs e)
        {
            cuadroBusqueda().Text = "";
            textoBusqueda = "";
            buscarPor = "";
            filtroEstado = "TODOS";
            cargarRegistros();
        }

        /// <summary>
        /// Muestra solo los registros activos.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void activosClic(object sender, RoutedEventArgs e)
        {
            filtroEstado = "ACTIVOS";
            cargarRegistros();
        }

        /// <summary>
        /// Muestra solo los registros inactivos.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void inactivosClic(object sender, RoutedEventArgs e)
        {
            filtroEstado = "INACTIVOS";
            cargarRegistros();
        }

        /// <summary>
        /// Ejecuta la búsqueda al presionar Enter.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void buscarTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                buscar("");
        }
    }
}
