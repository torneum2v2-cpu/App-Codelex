using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Codelex
{
    public delegate DataTable BuscarElementos(string texto);

    public class ColumnaLista
    {
        public string encabezado;
        public string columna;
        public double ancho;
        public bool esTelefono;

        public ColumnaLista(string encabezado, string columna, double ancho, bool esTelefono)
        {
            this.encabezado = encabezado;
            this.columna = columna;
            this.ancho = ancho;
            this.esTelefono = esTelefono;
        }
    }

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

    public partial class ElegirDeLista : VentanaCodelex
    {
        OpcionesElegir opciones;

        public DataRowView? elegido = null;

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

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            cargarLista();
            txtBuscar.Focus();
        }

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

        private void buscarClic(object sender, RoutedEventArgs e)
        {
            cargarLista();
        }

        private void buscarTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                cargarLista();
        }

        private void seleccionarClic(object sender, RoutedEventArgs e)
        {
            elegir();
        }

        private void listaDobleClic(object sender, MouseButtonEventArgs e)
        {
            elegir();
        }

        private void cancelarClic(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
