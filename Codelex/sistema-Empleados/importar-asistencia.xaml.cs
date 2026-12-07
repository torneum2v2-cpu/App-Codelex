using Codelex.AccesoDatos;
using Microsoft.Win32;
using System.Data;
using System.IO;
using System.Text;
using System.Windows;

namespace Codelex
{
    public partial class ImportarAsistencia : VentanaCodelex
    {
        AsistenciaBD asistenciaBD = new AsistenciaBD();
        DataTable filas;

        public ImportarAsistencia()
        {
            InitializeComponent();
            tituloMensajes = "Importar asistencia";

            filas = asistenciaBD.crearTablaVista();
            dgFilas.ItemsSource = filas.DefaultView;
        }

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
                    mostrarAviso(problema);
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
                mostrarMensaje(true, "Ejemplo guardado. Cambie las identidades y las fechas por las reales.");
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void importarClic(object sender, RoutedEventArgs e)
        {
            string pregunta = "¿Importar " + filas.Rows.Count + " registros de asistencia? Se guardan todos juntos y no se pueden deshacer desde el programa.";
            if (!preguntar(pregunta))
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
