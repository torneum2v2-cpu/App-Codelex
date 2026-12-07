using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Codelex
{
    /// <summary>
    /// Método que busca los elementos de la lista según el texto escrito.
    /// </summary>
    /// <param name="texto">Texto escrito en el cuadro de búsqueda.</param>
    /// <returns>Tabla con los elementos encontrados.</returns>
    public delegate DataTable BuscarElementos(string texto);

    /// <summary>
    /// Columna que se muestra en la lista para elegir.
    /// </summary>
    public class ColumnaLista
    {
        public string encabezado;
        public string columna;
        public double ancho;
        public bool esTelefono;

        /// <summary>
        /// Crea la columna con sus valores.
        /// </summary>
        /// <param name="encabezado">Título de la columna.</param>
        /// <param name="columna">Nombre del dato que muestra.</param>
        /// <param name="ancho">Ancho relativo.</param>
        /// <param name="esTelefono">true si el dato es un teléfono y se muestra con el formato +504.</param>
        public ColumnaLista(string encabezado, string columna, double ancho, bool esTelefono)
        {
            this.encabezado = encabezado;
            this.columna = columna;
            this.ancho = ancho;
            this.esTelefono = esTelefono;
        }
    }

    /// <summary>
    /// Textos, columnas y búsqueda de una ventana para elegir un elemento (cliente, empleado...).
    /// </summary>
    public class OpcionesElegir
    {
        public string titulo = "";
        public string subtitulo = "";
        public string ayudaBusqueda = "";
        public string textoResultado = "";
        public string nota = "";
        public double ancho = 900;
        public BuscarElementos? buscar = null;
        public List<ColumnaLista> columnas = new List<ColumnaLista>();
    }

    /// <summary>
    /// Ventana única para buscar y elegir un elemento de una lista; reemplaza a las ventanas
    /// repetidas para elegir cliente y elegir empleado.
    /// </summary>
    public partial class ElegirDeLista : VentanaCodelex
    {
        OpcionesElegir opciones;

        public DataRowView? elegido = null;

        /// <summary>
        /// Crea la ventana con los textos y las columnas indicadas.
        /// </summary>
        /// <param name="opciones">Qué se va a elegir, cómo se busca y qué columnas se muestran.</param>
        public ElegirDeLista(OpcionesElegir opciones)
        {
            InitializeComponent();

            this.opciones = opciones;
            tituloMensajes = opciones.titulo;

            Width = opciones.ancho;
            txtTitulo.Text = opciones.titulo;
            txtSubtitulo.Text = opciones.subtitulo;
            txtBuscar.ToolTip = opciones.ayudaBusqueda;
            txtNota.Text = opciones.nota;

            foreach (ColumnaLista columna in opciones.columnas)
            {
                Binding enlace = new Binding(columna.columna);
                if (columna.esTelefono)
                    enlace.Converter = new FormatoTelefono();

                DataGridTextColumn nueva = new DataGridTextColumn();
                nueva.Header = columna.encabezado;
                nueva.Binding = enlace;
                nueva.Width = new DataGridLength(columna.ancho, DataGridLengthUnitType.Star);
                dgLista.Columns.Add(nueva);
            }
        }

        /// <summary>
        /// Carga la lista al abrir la ventana.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            cargarLista();
            txtBuscar.Focus();
        }

        /// <summary>
        /// Busca con el texto escrito y llena la tabla.
        /// </summary>
        private void cargarLista()
        {
            try
            {
                DataTable tabla = opciones.buscar!(txtBuscar.Text.Trim());
                dgLista.ItemsSource = tabla.DefaultView;
                txtResultado.Text = opciones.textoResultado + " (" + tabla.Rows.Count + ")";
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        /// <summary>
        /// Confirma el elemento seleccionado y cierra el cuadro.
        /// </summary>
        private void elegir()
        {
            if (dgLista.SelectedItem == null)
            {
                mostrarMensaje(false, "Seleccione un elemento de la tabla.");
                return;
            }

            elegido = (DataRowView)dgLista.SelectedItem;
            DialogResult = true;
        }

        /// <summary>
        /// Busca con el botón Buscar.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void buscarClic(object sender, RoutedEventArgs e)
        {
            cargarLista();
        }

        /// <summary>
        /// Busca al presionar Enter.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void buscarTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                cargarLista();
        }

        /// <summary>
        /// Elige con el botón Seleccionar.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void seleccionarClic(object sender, RoutedEventArgs e)
        {
            elegir();
        }

        /// <summary>
        /// Elige con doble clic en la tabla.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void listaDobleClic(object sender, MouseButtonEventArgs e)
        {
            elegir();
        }

        /// <summary>
        /// Cierra sin elegir nada.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void cancelarClic(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
