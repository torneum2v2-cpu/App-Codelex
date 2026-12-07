using Codelex.AccesoDatos;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Codelex
{
    public partial class IngresarOrden : VentanaCodelex
    {
        Orden ordenBD = new Orden();
        Cliente clienteBD = new Cliente();
        Vehiculo vehiculoBD = new Vehiculo();

        string clienteRtn = "";
        DataTable servicios = new DataTable();
        DataTable empleados = new DataTable();
        DataTable locacionesCliente = new DataTable();

        string cotizacionId = "";
        int personasNecesarias = 0;
        DataRow? cotizacionInicial = null;

        public IngresarOrden()
        {
            InitializeComponent();
            tituloMensajes = "Órdenes";

            txtDescripcionLimpieza.MaxLength = 200;
            txtPisoArea.MaxLength = 20;
            txtDireccionLimpieza.IsReadOnly = true;
            cmbTipoLocacion.IsEnabled = false;

            cmbLocacion.SelectionChanged += locacionSeleccionCambiada;
            Loaded += ventanaCargada;
        }
        public IngresarOrden(DataRow cotizacion) : this()
        {
            cotizacionInicial = cotizacion;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                cargarListas();

                if (cotizacionInicial != null)
                    cargarCotizacion(cotizacionInicial);
                else
                    nuevaOrden();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cargarListas()
        {
            llenarCombo(cmbEstado, ordenBD.listarEstadosOrden(), "estado_orden_id", "nombre_estado_orden");
            servicios = ordenBD.listarServicios();

            empleados = ordenBD.listarEmpleados();
            llenarCombo(cmbSupervisor, ordenBD.listarSupervisores(), "empleado_id", "nombre_completo");

            cmbTurno.Items.Clear();
            cmbTurno.Items.Add("Mañana");
            cmbTurno.Items.Add("Tarde");
            cmbTurno.Items.Add("Noche");

            cargarVehiculos();
        }

        private void llenarCombo(ComboBox combo, DataTable tabla, string columnaId, string columnaTexto)
        {
            combo.Items.Clear();

            foreach (DataRow fila in tabla.Rows)
            {
                combo.Items.Add(new ItemLista(Convert.ToInt32(fila[columnaId]), "" + fila[columnaTexto], ""));
            }
        }

        private void cargarVehiculos()
        {
            cmbVehiculo.Items.Clear();

            DataTable tabla = vehiculoBD.buscarVehiculos("", "ACTIVOS");

            foreach (DataRow fila in tabla.Rows)
            {
                string texto = fila["placa"] + " - " + fila["marca_vehiculo"] + " " + fila["modelo_vehiculo"];
                cmbVehiculo.Items.Add(new ItemLista(Convert.ToInt32(fila["vehiculo_id"]), texto, ""));
            }
        }

        private void cargarEmpleadosDisponibles()
        {
            lstEmpleadosDisponibles.Items.Clear();
            lstEmpleadosAsignados.Items.Clear();

            foreach (DataRow fila in empleados.Rows)
            {
                string texto = "" + fila["nombre_completo"];

                if (Convert.ToInt32(fila["ocupado"]) == 1)
                    texto += "  (en otra orden en proceso)";

                lstEmpleadosDisponibles.Items.Add(new ItemLista(Convert.ToInt32(fila["empleado_id"]), texto, ""));
            }

            mostrarPersonasNecesarias();
        }

        private void mostrarPersonasNecesarias()
        {
            if (personasNecesarias <= 0)
            {
                lblPersonasNecesarias.Text = "";
                return;
            }

            lblPersonasNecesarias.Text = "La cotización necesita al menos " + personasNecesarias + " empleados (puede asignar más). Asignados: "
                                         + lstEmpleadosAsignados.Items.Count + ".";
        }

        private void cargarLocaciones(string rtn)
        {
            cmbLocacion.Items.Clear();

            locacionesCliente = clienteBD.locacionesPorCliente(rtn);

            foreach (DataRow fila in locacionesCliente.Rows)
            {
                cmbLocacion.Items.Add(new ItemLista(Convert.ToInt32(fila["locacion_id"]), "" + fila["nombre_locacion"], ""));
            }

            if (locacionesCliente.Rows.Count == 0)
                aviso("Este cliente no tiene locaciones registradas. Regístrelas desde Clientes.");
        }

        private void seleccionarPorTexto(ComboBox combo, string texto)
        {
            foreach (ItemLista item in combo.Items)
            {
                if (item.texto == texto)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }

            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }

        private void moverSeleccionado(ListBox origen, ListBox destino)
        {
            ItemLista item = origen.SelectedItem as ItemLista;

            if (item == null)
                return;

            origen.Items.Remove(item);
            destino.Items.Add(item);
            mostrarPersonasNecesarias();
        }

        private void nuevaOrden()
        {
            txtNOrden.Text = "(automático)";
            dpFechaSolicitud.SelectedDate = DateTime.Today;
            dpFechaLimpieza.SelectedDate = null;

            seleccionarPorTexto(cmbEstado, "Pendiente");
            cmbSupervisor.SelectedIndex = -1;

            if (!Sesion.esAdministrador())
            {
                if (cmbSupervisor.Items.Count > 0)
                    cmbSupervisor.SelectedIndex = 0;

                cmbSupervisor.IsEnabled = false;
            }

            cmbVehiculo.SelectedIndex = -1;
            cmbTurno.SelectedIndex = -1;

            lstActividadesOrden.Items.Clear();
            lstNecesidades.Items.Clear();
            txtServicio.Text = "";
            lblPersonasNecesarias.Text = "";
            personasNecesarias = 0;

            txtPisoArea.Text = "";
            txtDescripcionLimpieza.Text = "";

            cotizacionId = "";
            txtCotizacion.Text = "";
            txtTotalCotizacion.Text = "";
            lstCotizacion.Items.Clear();

            cargarEmpleadosDisponibles();
            limpiarCliente();
            irAPaso(1);
        }

        private void cargarCotizacion(DataRow cotizacion)
        {
            nuevaOrden();

            cotizacionId = "" + cotizacion["cotizacion_id"];
            txtCotizacion.Text = cotizacionId;
            txtDescripcionLimpieza.Text = "" + cotizacion["observacion"];
            txtTotalCotizacion.Text = "Total cotizado: L " + Convert.ToDecimal(cotizacion["precio_cotizado"]).ToString("N2");

            DataTable cliente = clienteBD.obtenerCliente("" + cotizacion["identificacion_cliente"]);
            if (cliente.Rows.Count > 0)
                llenarCliente(cliente.Rows[0]);

            if (cotizacion["locacion_id"] != DBNull.Value)
                seleccionarPorId(cmbLocacion, Convert.ToInt32(cotizacion["locacion_id"]));

            foreach (DataRow servicio in servicios.Rows)
            {
                if (Convert.ToInt32(servicio["servicio_id"]) == Convert.ToInt32(cotizacion["servicio_id"]))
                    txtServicio.Text = "" + servicio["nombre_servicio"];
            }

            DataTable detalle = ordenBD.detalleCotizacion(cotizacionId);
            foreach (DataRow linea in detalle.Rows)
            {
                string texto = linea["concepto"] + "   L " + Convert.ToDecimal(linea["subtotal"]).ToString("N2");
                lstCotizacion.Items.Add(texto);

                if (Convert.ToInt32(linea["actividad_id"]) != 0)
                    lstActividadesOrden.Items.Add(linea["concepto"]);
            }

            DataTable necesidades = ordenBD.resumenCotizacion(cotizacionId);
            foreach (DataRow fila in necesidades.Rows)
            {
                lstNecesidades.Items.Add(ordenBD.textoNecesidad(fila));

                if (("" + fila["tipo"]) == "Personas")
                    personasNecesarias = Convert.ToInt32(fila["cantidad"]);
            }

            mostrarPersonasNecesarias();
        }

        private void seleccionarPorId(ComboBox combo, int id)
        {
            foreach (ItemLista item in combo.Items)
            {
                if (item.id == id)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
        }

        private void limpiarCliente()
        {
            clienteRtn = "";

            txtIdentidad.Text = "";
            txtEmpresa.Text = "";
            txtContacto.Text = "";
            txtApellido.Text = "";
            txtTelefono.Text = "";
            txtCorreo.Text = "";

            cmbLocacion.Items.Clear();
        }

        private void cambiarCotizacionClic(object sender, RoutedEventArgs e)
        {
            DataRow? cotizacion = SeleccionarCotizacion.elegir(this, "");

            if (cotizacion == null)
                return;

            try
            {
                cargarCotizacion(cotizacion);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void llenarCliente(DataRow fila)
        {
            clienteRtn = "" + fila["identificacion_cliente"];

            txtIdentidad.Text = clienteRtn;
            txtEmpresa.Text = "" + fila["nombre_empresa"];
            txtContacto.Text = "" + fila["nombre_cliente"];
            txtApellido.Text = "" + fila["apellido_cliente"];
            txtTelefono.Text = Validacion.formatoTelefono("" + fila["telefono_cliente"]);
            txtCorreo.Text = "" + fila["correo_cliente"];

            try
            {
                cargarLocaciones(clienteRtn);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void locacionSeleccionCambiada(object sender, SelectionChangedEventArgs e)
        {
            cmbTipoLocacion.Items.Clear();
            txtDireccionLimpieza.Text = "";

            int locacionId = idSeleccionado(cmbLocacion);
            if (locacionId == 0)
                return;

            foreach (DataRow fila in locacionesCliente.Rows)
            {
                if (Convert.ToInt32(fila["locacion_id"]) == locacionId)
                {
                    cmbTipoLocacion.Items.Add("" + fila["tipo_locacion"]);
                    cmbTipoLocacion.SelectedIndex = 0;
                    txtDireccionLimpieza.Text = "" + fila["direccion"];
                }
            }
        }

        private void agregarEmpleadoClic(object sender, RoutedEventArgs e)
        {
            moverSeleccionado(lstEmpleadosDisponibles, lstEmpleadosAsignados);
        }

        private void quitarEmpleadoClic(object sender, RoutedEventArgs e)
        {
            moverSeleccionado(lstEmpleadosAsignados, lstEmpleadosDisponibles);
        }

        private void guardarOrdenClic(object sender, RoutedEventArgs e)
        {
            for (int paso = 1; paso <= 3; paso++)
            {
                string problema = validarPaso(paso);

                if (problema != "")
                {
                    irAPaso(paso);
                    mostrarErrorPaso(problema);
                    return;
                }
            }

            DatosOrden datos = armarDatos();

            try
            {
                string mensaje;
                string ordenId;

                bool guardada = ordenBD.guardarOrden(datos, out mensaje, out ordenId);

                mostrarMensaje(guardada, mensaje);

                if (guardada)
                    Close();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void cancelarClic(object sender, RoutedEventArgs e)
        {
            if (clienteRtn != "")
            {
                if (!preguntar("¿Desea cancelar la orden? Se perderán los datos ingresados."))
                    return;
            }

            Close();
        }


        int pasoActual = 1;

        private void irAPaso(int paso)
        {
            pasoActual = paso;

            if (paso == 1)
                panelPaso1.Visibility = Visibility.Visible;
            else
                panelPaso1.Visibility = Visibility.Collapsed;
            if (paso == 2)
                panelPaso2.Visibility = Visibility.Visible;
            else
                panelPaso2.Visibility = Visibility.Collapsed;
            if (paso == 3)
                panelPaso3.Visibility = Visibility.Visible;
            else
                panelPaso3.Visibility = Visibility.Collapsed;

            if (paso > 1)
                btnAtras.Visibility = Visibility.Visible;
            else
                btnAtras.Visibility = Visibility.Collapsed;
            if (paso < 3)
                btnSiguiente.Visibility = Visibility.Visible;
            else
                btnSiguiente.Visibility = Visibility.Collapsed;
            if (paso == 3)
                btnGuardarOrden.Visibility = Visibility.Visible;
            else
                btnGuardarOrden.Visibility = Visibility.Collapsed;

            txtErrorPaso.Visibility = Visibility.Collapsed;

            pintarIndicador(1, circulo1, numero1, titulo1);
            pintarIndicador(2, circulo2, numero2, titulo2);
            pintarIndicador(3, circulo3, numero3, titulo3);

            if (paso == 3)
                armarResumen();

            scrollPasos.ScrollToTop();
        }

        private void pintarIndicador(int numero, Border circulo, TextBlock texto, TextBlock titulo)
        {
            if (numero < pasoActual)
            {
                circulo.Background = (Brush)FindResource("PillText");
                texto.Text = "✓";
                texto.Foreground = Brushes.White;
                titulo.Foreground = (Brush)FindResource("DarkText");
                titulo.FontWeight = FontWeights.SemiBold;
            }
            else if (numero == pasoActual)
            {
                circulo.Background = (Brush)FindResource("Primary");
                texto.Text = numero.ToString();
                texto.Foreground = Brushes.White;
                titulo.Foreground = (Brush)FindResource("DarkText");
                titulo.FontWeight = FontWeights.Bold;
            }
            else
            {
                circulo.Background = (Brush)FindResource("CardLine");
                texto.Text = numero.ToString();
                texto.Foreground = (Brush)FindResource("SoftText");
                titulo.Foreground = (Brush)FindResource("SoftText");
                titulo.FontWeight = FontWeights.SemiBold;
            }
        }

        private void avanzarHasta(int destino)
        {
            for (int paso = pasoActual; paso < destino; paso++)
            {
                string problema = validarPaso(paso);

                if (problema != "")
                {
                    irAPaso(paso);
                    mostrarErrorPaso(problema);
                    return;
                }
            }

            irAPaso(destino);
        }

        private DatosOrden armarDatos()
        {
            DatosOrden datos = new DatosOrden();

            datos.cotizacionId = cotizacionId;
            datos.rtn = clienteRtn;
            datos.locacionId = idSeleccionado(cmbLocacion);
            datos.supervisorId = idSeleccionado(cmbSupervisor);
            datos.vehiculoId = idSeleccionado(cmbVehiculo);
            datos.fechaSolicitud = dpFechaSolicitud.SelectedDate;
            datos.fechaServicio = dpFechaLimpieza.SelectedDate;
            datos.estadoId = idSeleccionado(cmbEstado);
            datos.observaciones = txtDescripcionLimpieza.Text;
            datos.turno = "" + cmbTurno.SelectedItem;
            datos.pisoArea = txtPisoArea.Text;
            datos.personasNecesarias = personasNecesarias;
            datos.cantidadActividades = lstActividadesOrden.Items.Count;

            foreach (ItemLista item in lstEmpleadosAsignados.Items)
            {
                datos.empleados.Add(item.id);
            }

            return datos;
        }

        private string validarPaso(int paso)
        {
            return ordenBD.validarPaso(armarDatos(), paso);
        }

        private void mostrarErrorPaso(string mensaje)
        {
            txtErrorPaso.Text = mensaje;
            txtErrorPaso.Visibility = Visibility.Visible;
        }

        private void armarResumen()
        {
            string fecha = dpFechaLimpieza.SelectedDate == null
                ? ""
                : dpFechaLimpieza.SelectedDate.Value.ToString("dd/MM/yyyy");

            txtResumen.Text =
                "Cotización: " + txtCotizacion.Text + "  |  " + txtTotalCotizacion.Text + "\n" +
                "Cliente: " + txtEmpresa.Text + " (" + txtContacto.Text + " " + txtApellido.Text + ")\n" +
                "Servicio: " + txtServicio.Text + " (" + lstActividadesOrden.Items.Count + " actividades)\n" +
                "Lugar: " + cmbLocacion.SelectedItem + " - " + txtDireccionLimpieza.Text + "\n" +
                "Fecha de limpieza: " + fecha + "\n" +
                "Supervisor: " + cmbSupervisor.SelectedItem;
        }

        private void pasoClic(object sender, MouseButtonEventArgs e)
        {
            int destino = int.Parse("" + ((FrameworkElement)sender).Tag);

            if (destino < pasoActual)
                irAPaso(destino);
            else if (destino > pasoActual)
                avanzarHasta(destino);
        }

        private void siguienteClic(object sender, RoutedEventArgs e)
        {
            avanzarHasta(pasoActual + 1);
        }

        private void atrasClic(object sender, RoutedEventArgs e)
        {
            if (pasoActual > 1)
                irAPaso(pasoActual - 1);
        }

    }
}