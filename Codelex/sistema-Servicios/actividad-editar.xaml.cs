using Codelex.AccesoDatos;
using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Codelex
{
    public partial class ActividadEditar : VentanaCodelex
    {
        ServicioBD servicioBD = new ServicioBD();
        InventarioBD inventarioBD = new InventarioBD();
        DatosActividad datos;

        int servicioInicial;
        DataRow? actividad;

        public bool guardada = false;

        public ActividadEditar(int servicioInicial, DataRow? actividad)
        {
            InitializeComponent();
            tituloMensajes = "Servicios";

            this.servicioInicial = servicioInicial;
            this.actividad = actividad;

            datos = servicioBD.crearDatosActividad();
            dgRangos.ItemsSource = datos.rangos.DefaultView;
            dgProductos.ItemsSource = datos.productos.DefaultView;
            dgEquipos.ItemsSource = datos.equipos.DefaultView;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                mostrarServicio();
                cargarUnidades();
                cargarProductos(0);
                cargarEquipos("");

                if (actividad != null)
                    cargarActividad();

                txtActividad.Focus();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void mostrarServicio()
        {
            if (actividad != null)
            {
                string servicios = "" + actividad["servicios"];

                if (servicios == "")
                    txtServicioDestino.Text = "Actividad suelta (sin servicio)";
                else
                    txtServicioDestino.Text = "Se usa en: " + servicios;

                return;
            }

            foreach (DataRow fila in servicioBD.listarServiciosGestion().Rows)
            {
                if (Convert.ToInt32(fila["servicio_id"]) == servicioInicial)
                    txtServicioDestino.Text = "Se agregará a: " + fila["nombre_servicio"];
            }
        }

        private void cargarUnidades()
        {
            cmbUnidad.Items.Clear();

            foreach (DataRow fila in servicioBD.listarUnidades().Rows)
                cmbUnidad.Items.Add("" + fila["nombre_unidad"]);
        }

        private void unidadElegida(object sender, SelectionChangedEventArgs e)
        {
            if (cmbUnidad.SelectedItem != null)
                txtUnidad.Text = "" + cmbUnidad.SelectedItem;
        }

        private void cargarProductos(int seleccionar)
        {
            cmbProducto.Items.Clear();

            foreach (DataRow fila in servicioBD.listarProductosCatalogo().Rows)
            {
                string texto = "" + fila["nombre_producto"];
                if ("" + fila["tipo_producto"] != "")
                    texto = texto + " (" + fila["tipo_producto"] + ")";

                ItemLista item = new ItemLista(Convert.ToInt32(fila["producto_id"]), texto, "" + fila["tipo_producto"]);
                cmbProducto.Items.Add(item);

                if (item.id == seleccionar)
                    cmbProducto.SelectedItem = item;
            }
        }

        private void cargarEquipos(string seleccionar)
        {
            cmbEquipo.Items.Clear();

            foreach (DataRow fila in servicioBD.listarEquiposCatalogo().Rows)
                cmbEquipo.Items.Add("" + fila["nombre_equipo"]);

            if (seleccionar != "")
                cmbEquipo.SelectedItem = seleccionar;
        }

        private void cargarActividad()
        {
            if (actividad == null)
                return;

            int actividadId = Convert.ToInt32(actividad["actividad_id"]);
            datos.actividadId = actividadId;

            txtTituloActividad.Text = "Editar actividad";
            txtActividad.Text = "" + actividad["descripcion"];
            txtUnidad.Text = "" + actividad["unidad"];

            decimal rendimiento = Convert.ToDecimal(actividad["rendimiento"]);
            if (rendimiento > 0)
                txtRendimiento.Text = rendimiento.ToString("0.##", CultureInfo.InvariantCulture);

            foreach (DataRow fila in servicioBD.listarRangos(actividadId).Rows)
                datos.rangos.Rows.Add(fila["desde"], fila["hasta"], fila["cantidad_personas"]);

            foreach (DataRow fila in servicioBD.listarProductosActividad(actividadId).Rows)
                datos.productos.Rows.Add(fila["producto_id"], fila["nombre_producto"], fila["tipo_producto"], fila["cantidad_por_unidad"]);

            foreach (DataRow fila in servicioBD.listarEquiposActividad(actividadId).Rows)
                datos.equipos.Rows.Add(fila["nombre_equipo"]);
        }


        private void agregarRangoClic(object sender, RoutedEventArgs e)
        {
            string mensaje;

            if (!servicioBD.agregarRango(datos.rangos, txtDesde.Text, txtHasta.Text, txtPersonas.Text, out mensaje))
            {
                mostrarAviso(mensaje);
                return;
            }

            txtDesde.Text = "";
            txtHasta.Text = "";
            txtPersonas.Text = "";
            txtDesde.Focus();
        }

        private void quitarRangoClic(object sender, RoutedEventArgs e)
        {
            quitarFila(dgRangos, datos.rangos, "un rango");
        }


        private void agregarProductoClic(object sender, RoutedEventArgs e)
        {
            ItemLista? item = cmbProducto.SelectedItem as ItemLista;
            string mensaje;

            if (item == null)
            {
                mostrarAviso("Elija un producto.");
                return;
            }

            if (!servicioBD.agregarProducto(datos.productos, item.id, nombreSinTipo(item), item.tipo, txtCantidadProducto.Text, out mensaje))
            {
                mostrarAviso(mensaje);
                return;
            }

            cmbProducto.SelectedItem = null;
            txtCantidadProducto.Text = "";
        }

        private string nombreSinTipo(ItemLista item)
        {
            if (item.tipo == "")
                return item.texto;

            return item.texto.Substring(0, item.texto.Length - item.tipo.Length - 3);
        }

        private void nuevoProductoClic(object sender, RoutedEventArgs e)
        {
            NuevoProductoEquipo ventana = new NuevoProductoEquipo("producto");
            ventana.Owner = this;
            ventana.ShowDialog();

            if (!ventana.registrado)
                return;

            string mensaje;

            if (!servicioBD.agregarProducto(datos.productos, 0, ventana.nombre, ventana.tipo, ventana.cantidad, out mensaje))
                mostrarAviso(mensaje);
        }

        private void quitarProductoClic(object sender, RoutedEventArgs e)
        {
            quitarFila(dgProductos, datos.productos, "un producto");
        }


        private void agregarEquipoClic(object sender, RoutedEventArgs e)
        {
            string mensaje;
            string nombre = "";

            if (cmbEquipo.SelectedItem != null)
                nombre = "" + cmbEquipo.SelectedItem;

            if (!servicioBD.agregarEquipo(datos.equipos, nombre, out mensaje))
            {
                mostrarAviso(mensaje);
                return;
            }

            cmbEquipo.SelectedItem = null;
        }

        private void nuevoEquipoClic(object sender, RoutedEventArgs e)
        {
            NuevoProductoEquipo ventana = new NuevoProductoEquipo("equipo");
            ventana.Owner = this;
            ventana.ShowDialog();

            if (!ventana.registrado)
                return;

            string mensaje;

            if (!servicioBD.agregarEquipo(datos.equipos, ventana.nombre, out mensaje))
                mostrarAviso(mensaje);
        }

        private void quitarEquipoClic(object sender, RoutedEventArgs e)
        {
            quitarFila(dgEquipos, datos.equipos, "un equipo");
        }

        private void quitarFila(DataGrid cuadricula, DataTable tabla, string texto)
        {
            DataRowView? fila = cuadricula.SelectedItem as DataRowView;

            if (fila == null)
            {
                mostrarAviso("Seleccione " + texto + " de la tabla.");
                return;
            }

            tabla.Rows.Remove(fila.Row);
        }


        private void guardarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                decimal rendimiento = 0;

                if (txtRendimiento.Text.Trim() != "" && !servicioBD.leerDecimal(txtRendimiento.Text, out rendimiento))
                {
                    mostrarAviso("El rendimiento no es un número válido.");
                    return;
                }

                datos.servicioId = servicioInicial;
                datos.descripcion = txtActividad.Text;
                datos.unidad = txtUnidad.Text;
                datos.rendimiento = rendimiento;

                string mensaje;
                int idGuardado;

                bool guardado = servicioBD.guardarActividad(datos, out mensaje, out idGuardado);

                mostrarMensaje(guardado, mensaje);

                if (guardado)
                {
                    guardada = true;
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
