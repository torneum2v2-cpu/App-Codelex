using Codelex.AccesoDatos;
using System.Data;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class Servicios : VentanaCodelex
    {
        ServicioBD servicioBD = new ServicioBD();

        int servicioActual = 0;
        bool cargando = false;

        public Servicios()
        {
            InitializeComponent();
            tituloMensajes = "Servicios";
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            cargarServicios(0);
        }

        private void cargarServicios(int seleccionar)
        {
            try
            {
                cargando = true;

                DataTable tabla = servicioBD.listarServiciosGestion();
                dgServicios.ItemsSource = tabla.DefaultView;

                servicioActual = 0;
                txtServicio.Text = "";

                foreach (DataRowView fila in dgServicios.Items)
                {
                    if (Convert.ToInt32(fila["servicio_id"]) == seleccionar)
                    {
                        dgServicios.SelectedItem = fila;
                        servicioActual = seleccionar;
                        txtServicio.Text = "" + fila["nombre_servicio"];
                    }
                }

                cargando = false;
                cargarActividades();
            }
            catch (Exception ex)
            {
                cargando = false;
                mostrarError(ex);
            }
        }

        private void cargarActividades()
        {
            try
            {
                DataTable tabla = servicioBD.listarActividades(servicioActual);
                dgActividades.ItemsSource = tabla.DefaultView;

                if (servicioActual == 0)
                    txtTituloActividades.Text = "Todas las actividades";
                else
                    txtTituloActividades.Text = "Actividades de " + txtServicio.Text;

                cargarDisponibles();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void servicioSeleccionado(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (cargando)
                return;

            DataRowView? fila = dgServicios.SelectedItem as DataRowView;

            if (fila == null)
            {
                servicioActual = 0;
                txtServicio.Text = "";
            }
            else
            {
                servicioActual = Convert.ToInt32(fila["servicio_id"]);
                txtServicio.Text = "" + fila["nombre_servicio"];
            }

            cargarActividades();
        }

        private void nuevoServicioClic(object sender, RoutedEventArgs e)
        {
            dgServicios.SelectedItem = null;
            servicioActual = 0;
            txtServicio.Text = "";
            cargarActividades();
            txtServicio.Focus();
        }

        private void guardarServicioClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;
                int idGuardado;

                bool guardado = servicioBD.guardarServicio(servicioActual, txtServicio.Text, out mensaje, out idGuardado);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                    cargarServicios(idGuardado);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void eliminarServicioClic(object sender, RoutedEventArgs e)
        {
            if (faltaSeleccion(servicioActual == 0, "un servicio"))
                return;

            string pregunta = "¿Eliminar el servicio " + txtServicio.Text + "?";
            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool eliminado = servicioBD.eliminarServicio(servicioActual, out mensaje);

                mostrarMensaje(eliminado, mensaje);

                if (eliminado)
                    cargarServicios(0);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void verTodasClic(object sender, RoutedEventArgs e)
        {
            nuevoServicioClic(sender, e);
        }

        private void nuevaActividadClic(object sender, RoutedEventArgs e)
        {
            abrirEditor(servicioActual, null);
        }

        private void editarActividadClic(object sender, RoutedEventArgs e)
        {
            DataRowView? fila = dgActividades.SelectedItem as DataRowView;

            if (faltaSeleccion(fila == null, "una actividad"))
                return;

            abrirEditor(servicioActual, fila!.Row);
        }

        private void actividadDobleClic(object sender, MouseButtonEventArgs e)
        {
            if (dgActividades.SelectedItem != null)
                editarActividadClic(sender, e);
        }

        private void abrirEditor(int servicioId, DataRow? actividad)
        {
            ActividadEditar ventana = new ActividadEditar(servicioId, actividad);
            ventana.Owner = this;
            ventana.ShowDialog();

            if (ventana.guardada)
                cargarServicios(servicioActual);
        }

        private void cargarDisponibles()
        {
            cmbDisponibles.Items.Clear();

            if (servicioActual == 0)
            {
                panelAgregar.Visibility = Visibility.Collapsed;
                btnQuitar.IsEnabled = false;
                return;
            }

            foreach (DataRow fila in servicioBD.listarActividadesDisponibles(servicioActual).Rows)
            {
                string texto = fila["descripcion"] + " (" + fila["unidad"] + ")";
                cmbDisponibles.Items.Add(new ItemLista(Convert.ToInt32(fila["actividad_id"]), texto, ""));
            }

            panelAgregar.Visibility = Visibility.Visible;
            btnQuitar.IsEnabled = true;
        }

        private void agregarExistenteClic(object sender, RoutedEventArgs e)
        {
            ItemLista? item = cmbDisponibles.SelectedItem as ItemLista;

            if (item == null)
            {
                mostrarAviso("Elija la actividad que quiere agregar.");
                return;
            }

            try
            {
                string mensaje;
                bool agregada = servicioBD.agregarActividadAServicio(servicioActual, item.id, out mensaje);

                mostrarMensaje(agregada, mensaje);

                if (agregada)
                    cargarServicios(servicioActual);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void quitarDelServicioClic(object sender, RoutedEventArgs e)
        {
            DataRowView? fila = dgActividades.SelectedItem as DataRowView;

            if (servicioActual == 0 || fila == null)
            {
                mostrarAviso("Elija un servicio y una actividad de la tabla.");
                return;
            }

            string pregunta = "¿Quitar la actividad " + fila["descripcion"] + " del servicio " + txtServicio.Text
                              + "? La actividad no se borra.";
            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool quitada = servicioBD.quitarActividadDeServicio(servicioActual, Convert.ToInt32(fila["actividad_id"]), out mensaje);

                mostrarMensaje(quitada, mensaje);

                if (quitada)
                    cargarServicios(servicioActual);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void eliminarActividadClic(object sender, RoutedEventArgs e)
        {
            DataRowView? fila = dgActividades.SelectedItem as DataRowView;

            if (faltaSeleccion(fila == null, "una actividad"))
                return;

            string pregunta = "¿Eliminar la actividad " + fila!["descripcion"] + "?";
            if (!preguntar(pregunta))
                return;

            try
            {
                string mensaje;
                bool eliminada = servicioBD.eliminarActividad(Convert.ToInt32(fila["actividad_id"]), out mensaje);

                mostrarMensaje(eliminada, mensaje);

                if (eliminada)
                    cargarServicios(servicioActual);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

    }
}
