using Codelex.AccesoDatos;
using Microsoft.Win32;
using System.Data;
using System.IO;
using System.Text;
using System.Windows;

namespace Codelex
{
    /// <summary>
    /// Pantalla para cargar la asistencia de los empleados desde un archivo CSV, revisándola fila por fila antes de guardarla.
    /// </summary>
    public partial class ImportarAsistencia : VentanaCodelex
    {
        AsistenciaBD asistenciaBD = new AsistenciaBD();
        DataTable filas;

        /// <summary>
        /// Crea la ventana y deja la vista previa vacía.
        /// </summary>
        public ImportarAsistencia()
        {
            InitializeComponent();
            tituloMensajes = "Importar asistencia";

            filas = asistenciaBD.crearTablaVista();
            dgFilas.ItemsSource = filas.DefaultView;
        }

        /// <summary>
        /// Deja elegir el archivo CSV, lo lee y muestra cada fila con su estado.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void elegirArchivoClic(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialogo = new OpenFileDialog();
            dialogo.Filter = "Archivo CSV (*.csv)|*.csv";
            dialogo.Title = "Elija el archivo de asistencia";

            if (dialogo.ShowDialog() != true)
                return;

            try
            {
                txtArchivo.Text = dialogo.FileName;

                string problema = asistenciaBD.leerArchivo(dialogo.FileName, filas);
                if (problema != "")
                {
                    btnImportar.IsEnabled = false;
                    txtResumen.Text = problema;
                    MensajeCodelex.mostrar(this, "Importar asistencia", problema, false);
                    return;
                }

                asistenciaBD.revisarEnBaseDatos(filas);
                mostrarResumen();
            }
            catch (Exception ex)
            {
                filas.Rows.Clear();
                btnImportar.IsEnabled = false;
                mostrarError(ex);
            }
        }

        /// <summary>
        /// Muestra cuántas filas se pueden importar y activa el botón solo si todas están bien.
        /// </summary>
        private void mostrarResumen()
        {
            int problemas = asistenciaBD.contarProblemas(filas);
            int buenas = filas.Rows.Count - problemas;

            if (problemas == 0)
                txtResumen.Text = filas.Rows.Count + " filas listas para importar.";
            else
                txtResumen.Text = buenas + " filas listas y " + problemas + " con problemas. Corrija el archivo y vuelva a elegirlo.";

            btnImportar.IsEnabled = problemas == 0 && filas.Rows.Count > 0;
        }

        /// <summary>
        /// Guarda un archivo CSV de ejemplo con el formato que acepta la importación.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void guardarEjemploClic(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dialogo = new SaveFileDialog();
            dialogo.Filter = "Archivo CSV (*.csv)|*.csv";
            dialogo.FileName = "asistencia-ejemplo.csv";

            if (dialogo.ShowDialog() != true)
                return;

            try
            {
                File.WriteAllText(dialogo.FileName, asistenciaBD.textoPlantilla(), new UTF8Encoding(true));
                MensajeCodelex.mostrar(this, "Importar asistencia", "Ejemplo guardado. Cambie las identidades y las fechas por las reales.", true);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        /// <summary>
        /// Pide confirmación y guarda en la base de datos todas las filas del archivo.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void importarClic(object sender, RoutedEventArgs e)
        {
            string pregunta = "¿Importar " + filas.Rows.Count + " registros de asistencia? Se guardan todos juntos y no se pueden deshacer desde el programa.";
            if (!MensajeCodelex.preguntar(this, "Importar asistencia", pregunta))
                return;

            try
            {
                string mensaje;
                bool importado = asistenciaBD.importar(filas, out mensaje);

                mostrarMensaje(importado, mensaje);

                if (importado)
                {
                    filas.Rows.Clear();
                    txtArchivo.Text = "";
                    txtResumen.Text = mensaje;
                    btnImportar.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }
    }
}
