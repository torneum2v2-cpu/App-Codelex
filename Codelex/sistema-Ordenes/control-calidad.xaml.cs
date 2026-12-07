using Codelex.AccesoDatos;
using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public class ItemControl
    {
        public int ActividadId { get; set; } = 0;
        public string Descripcion { get; set; } = "";
        public bool Hecha { get; set; } = false;
        public string Detalle { get; set; } = "";
    }

    public partial class ControlCalidad : VentanaCodelex
    {
        GestionOrdenesBD gestionBD = new GestionOrdenesBD();
        ObservableCollection<ItemControl> items = new ObservableCollection<ItemControl>();
        DataTable actividades = new DataTable();
        string ordenId = "";

        public bool completada = false;

        public ControlCalidad(string ordenId)
        {
            InitializeComponent();
            tituloMensajes = "Control de calidad";

            this.ordenId = ordenId;
            lblTitulo.Text = "Control de calidad - " + ordenId;
            lstControl.ItemsSource = items;
            Loaded += ventanaCargada;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                cargarActividades();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargarActividades()
        {
            actividades = gestionBD.listarActividades(ordenId);
            items.Clear();

            foreach (DataRow fila in actividades.Rows)
            {
                ItemControl item = new ItemControl();
                item.ActividadId = Convert.ToInt32(fila["actividad_id"]);
                item.Descripcion = "" + fila["descripcion"];
                item.Hecha = Convert.ToBoolean(fila["estado"]);

                if (item.Hecha && fila["fecha_marcado"] != DBNull.Value)
                {
                    DateTime fecha = Convert.ToDateTime(fila["fecha_marcado"]);
                    item.Detalle = "Revisada el " + fecha.ToString("dd/MM/yyyy HH:mm") + " por " + fila["marcado_por"];
                }
                else if (item.Hecha)
                    item.Detalle = "Revisada";
                else
                    item.Detalle = "Pendiente de revisar";

                items.Add(item);
            }

            actualizarAvance();
        }

        private void actualizarAvance()
        {
            int total = items.Count;
            int hechas = gestionBD.contarRevisadas(actividades);

            lblProgreso.Text = "Revisadas " + hechas + " de " + total;
            barraProgreso.Maximum = Math.Max(total, 1);
            barraProgreso.Value = hechas;

            string error = gestionBD.validarControl(actividades, txtNota.Text);
            btnAprobar.IsEnabled = error == "";

            if (total == 0)
                lblEstadoControl.Text = "Esta orden no tiene actividades para revisar.";
            else if (hechas == total)
                lblEstadoControl.Text = "Todo está revisado. Ya puede aprobar el control y completar la orden.";
            else
                lblEstadoControl.Text = "Faltan " + (total - hechas) + " actividades. Mientras falte alguna, la orden sigue en proceso.";
        }

        private void actividadClic(object sender, RoutedEventArgs e)
        {
            CheckBox casilla = (CheckBox)sender;
            ItemControl item = (ItemControl)casilla.DataContext;
            bool hecha = casilla.IsChecked == true;

            try
            {
                string mensaje;
                bool guardado = gestionBD.marcarActividad(ordenId, item.ActividadId, hecha, out mensaje);

                if (!guardado)
                    mostrarAviso(mensaje);

                cargarActividades();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
                cargarActividades();
            }
        }

        private void aprobarClic(object sender, RoutedEventArgs e)
        {
            string error = gestionBD.validarControl(actividades, txtNota.Text);
            if (error != "")
            {
                mostrarAviso(error);
                return;
            }

            string pregunta = "¿Aprobar el control de calidad y completar la orden " + ordenId + "?\n\n"
                              + "Los equipos asignados quedarán libres y la orden ya no podrá cambiar de estado.";
            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool aprobado = gestionBD.completarConControl(ordenId, actividades, txtNota.Text, out mensaje);

                mostrarMensaje(aprobado, mensaje);

                if (aprobado)
                {
                    completada = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

    }
}
