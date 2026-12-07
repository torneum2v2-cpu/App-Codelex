using Codelex.AccesoDatos;
using global::Codelex.FacturasCotizaciones;
using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Codelex.Ordenes
{

        class OpcionFiltro
        {
            public int id;
            public string texto;

            public OpcionFiltro(int id, string texto)
            {
                this.id = id;
                this.texto = texto;
            }

            public override string ToString()
            {
                return texto;
            }
        }

        class FilaOrden
        {
            public string OrdenId { get; }
            public string Rtn { get; }
            public string Empresa { get; }
            public string Contacto { get; }
            public string Cliente { get; }
            public string Servicio { get; }
            public int SupervisorId { get; }
            public string Supervisor { get; }
            public DateTime? FechaSolicitud { get; }
            public DateTime? FechaServicio { get; }
            public int EstadoId { get; }
            public string Estado { get; }
            public Brush EstadoFondo { get; }
            public Brush EstadoTexto { get; }

            public bool EsFinal
            {
                get { return Estado == "Completada" || Estado == "Cancelada"; }
            }

            public FilaOrden(DataRow fila)
            {
                OrdenId = "" + fila["orden_id"];
                Rtn = "" + fila["identificacion_cliente"];
                Empresa = "" + fila["nombre_empresa"];
                Contacto = "" + fila["contacto"];
                Servicio = "" + fila["servicio"];
                SupervisorId = Convert.ToInt32(fila["supervisor_id"]);
                Estado = "" + fila["estado"];
                EstadoId = Convert.ToInt32(fila["estado_orden_id"]);
                FechaSolicitud = fecha(fila["fecha_solicitud"]);
                FechaServicio = fecha(fila["fecha_servicio"]);

                string supervisor = ("" + fila["supervisor"]).Trim();
                Supervisor = supervisor == "" ? "—" : supervisor;

                if (Empresa.Trim() != "")
                    Cliente = Empresa;
                else if (Contacto.Trim() != "")
                    Cliente = Contacto;
                else
                    Cliente = Rtn;

                switch (Estado)
                {
                    case "Pendiente":
                        EstadoFondo = VentanaCodelex.pincel("#FFF3D6");
                        EstadoTexto = VentanaCodelex.pincel("#9A6B00");
                        break;
                    case "En proceso":
                        EstadoFondo = VentanaCodelex.pincel("#E3F0FA");
                        EstadoTexto = VentanaCodelex.pincel("#1F6FB2");
                        break;
                    case "Completada":
                        EstadoFondo = VentanaCodelex.pincel("#E3F7F4");
                        EstadoTexto = VentanaCodelex.pincel("#14837A");
                        break;
                    case "Cancelada":
                        EstadoFondo = VentanaCodelex.pincel("#FBE6E6");
                        EstadoTexto = VentanaCodelex.pincel("#B03A3A");
                        break;
                    default:
                        EstadoFondo = VentanaCodelex.pincel("#EEF2F2");
                        EstadoTexto = VentanaCodelex.pincel("#5B7C78");
                        break;
                }
            }

            private static DateTime? fecha(object valor)
            {
                if (valor is DateTime fecha)
                    return fecha;

                return null;
            }

        }

        public partial class GestionOrdenes : VentanaCodelex
        {
            GestionOrdenesBD gestionBD = new GestionOrdenesBD();
            Orden ordenBD = new Orden();

            List<FilaOrden> todas = new List<FilaOrden>();
            List<OpcionFiltro> estadosOrden = new List<OpcionFiltro>();

            bool listo = false;
            bool reconstruyendo = false;

            string detalleMostrado = "";
            int facturaIdActual = 0;

        public GestionOrdenes()
            {
                InitializeComponent();
                tituloMensajes = "Gestión de órdenes";
                cmbCambiarEstado.SelectionChanged += cambiarEstadoSeleccionCambiada;
            }


            private void ventanaCargada(object sender, RoutedEventArgs e)
            {
                try
                {
                    cargarEstados();
                    limpiarDetalle();

                    listo = true;
                    cargarOrdenes("", true);
                }
                catch (Exception ex)
                {
                    mostrarError(ex);
                }
            }

            private void cargarEstados()
            {
                DataTable estados = ordenBD.listarEstadosOrden();

                cmbFiltroEstado.Items.Clear();
                cmbFiltroEstado.Items.Add(new OpcionFiltro(0, "Todos"));
                estadosOrden = new List<OpcionFiltro>();

                foreach (DataRow fila in estados.Rows)
                {
                    int id = Convert.ToInt32(fila["estado_orden_id"]);
                    string nombre = "" + fila["nombre_estado_orden"];

                    cmbFiltroEstado.Items.Add(new OpcionFiltro(id, nombre));
                    estadosOrden.Add(new OpcionFiltro(id, nombre));
                }

                cmbFiltroEstado.SelectedIndex = 0;
            }

            private void cargarOrdenes(string idSeleccionar, bool forzarDetalle)
            {
                try
                {
                    DataTable tabla = gestionBD.listarOrdenes();

                    todas = new List<FilaOrden>();
                    foreach (DataRow fila in tabla.Rows)
                    {
                        todas.Add(new FilaOrden(fila));
                    }

                    actualizarResumen();
                    reconstruirFiltroSupervisor();
                    aplicarFiltros(idSeleccionar, forzarDetalle);
                }
                catch (Exception ex)
                {
                    mostrarError(ex);
                }
            }

            private void actualizarResumen()
            {
                txtTotal.Text = todas.Count.ToString();
                txtPendientes.Text = todas.Count(f => f.Estado == "Pendiente").ToString();
                txtEnProceso.Text = todas.Count(f => f.Estado == "En proceso").ToString();
                txtCompletadas.Text = todas.Count(f => f.Estado == "Completada").ToString();
                txtCanceladas.Text = todas.Count(f => f.Estado == "Cancelada").ToString();
            }

            private void reconstruirFiltroSupervisor()
            {
                int previo = 0;
                if (cmbFiltroSupervisor.SelectedItem is OpcionFiltro actual)
                    previo = actual.id;

                bool estabaListo = listo;
                listo = false;

                cmbFiltroSupervisor.Items.Clear();
                cmbFiltroSupervisor.Items.Add(new OpcionFiltro(0, "Todos"));

                List<FilaOrden> supervisores = todas
                    .Where(f => f.SupervisorId > 0)
                    .GroupBy(f => f.SupervisorId)
                    .Select(g => g.First())
                    .OrderBy(f => f.Supervisor)
                    .ToList();

                foreach (FilaOrden f in supervisores)
                {
                    cmbFiltroSupervisor.Items.Add(new OpcionFiltro(f.SupervisorId, f.Supervisor));
                }

                cmbFiltroSupervisor.SelectedIndex = 0;
                foreach (OpcionFiltro item in cmbFiltroSupervisor.Items)
                {
                    if (item.id == previo)
                    {
                        cmbFiltroSupervisor.SelectedItem = item;
                        break;
                    }
                }

                listo = estabaListo;
            }


            private static bool contiene(string origen, string texto)
            {
                return CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                    origen, texto, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
            }

            private void aplicarFiltros(string idSeleccionar, bool forzarDetalle)
            {
                if (!listo)
                    return;

                string texto = txtBuscar.Text.Trim();
                int estadoId = cmbFiltroEstado.SelectedItem is OpcionFiltro estado ? estado.id : 0;
                int supervisorId = cmbFiltroSupervisor.SelectedItem is OpcionFiltro supervisor ? supervisor.id : 0;
                DateTime? desde = dpDesde.SelectedDate;
                DateTime? hasta = dpHasta.SelectedDate;

                List<FilaOrden> lista = new List<FilaOrden>();
                string aviso = "";

                if (desde.HasValue && hasta.HasValue && desde.Value.Date > hasta.Value.Date)
                {
                    aviso = "La fecha \"desde\" no puede ser posterior a la fecha \"hasta\".";
                }
                else
                {
                    foreach (FilaOrden f in todas)
                    {
                        if (estadoId > 0 && f.EstadoId != estadoId)
                            continue;
                        if (supervisorId > 0 && f.SupervisorId != supervisorId)
                            continue;

                        if (desde.HasValue || hasta.HasValue)
                        {
                            if (!f.FechaServicio.HasValue)
                                continue;
                            if (desde.HasValue && f.FechaServicio.Value.Date < desde.Value.Date)
                                continue;
                            if (hasta.HasValue && f.FechaServicio.Value.Date > hasta.Value.Date)
                                continue;
                        }

                        if (texto != "" &&
                            !contiene(f.OrdenId, texto) && !contiene(f.Rtn, texto) &&
                            !contiene(f.Empresa, texto) && !contiene(f.Contacto, texto))
                            continue;

                        lista.Add(f);
                    }
                }

                if (idSeleccionar == "" && dgOrdenes.SelectedItem is FilaOrden actual)
                    idSeleccionar = actual.OrdenId;

                reconstruyendo = true;
                dgOrdenes.ItemsSource = lista;
                FilaOrden? seleccionada = lista.FirstOrDefault(f => f.OrdenId == idSeleccionar);
                dgOrdenes.SelectedItem = seleccionada;
                reconstruyendo = false;

                if (aviso != "")
                    txtConteo.Text = aviso;
                else
                    txtConteo.Text = "Mostrando " + lista.Count + " de " + todas.Count + " órdenes";

                if (seleccionada == null)
                {
                    limpiarDetalle();
                }
                else
                {
                    dgOrdenes.ScrollIntoView(seleccionada);

                    if (forzarDetalle || seleccionada.OrdenId != detalleMostrado)
                        mostrarDetalle(seleccionada);
                    else
                        actualizarAcciones(seleccionada);
                }
            }

            private void buscarTextoCambiado(object sender, TextChangedEventArgs e)
            {
                aplicarFiltros("", false);
            }

            private void filtroCambiado(object sender, SelectionChangedEventArgs e)
            {
                aplicarFiltros("", false);
            }

            private void limpiarFiltrosClic(object sender, RoutedEventArgs e)
            {
                listo = false;
                txtBuscar.Text = "";
                cmbFiltroEstado.SelectedIndex = 0;
                cmbFiltroSupervisor.SelectedIndex = 0;
                dpDesde.SelectedDate = null;
                dpHasta.SelectedDate = null;
                listo = true;

                aplicarFiltros("", false);
                txtBuscar.Focus();
            }


            private void ordenesSeleccionCambiada(object sender, SelectionChangedEventArgs e)
            {
                if (reconstruyendo)
                    return;

                if (dgOrdenes.SelectedItem is FilaOrden fila)
                    mostrarDetalle(fila);
                else
                    limpiarDetalle();
            }

            private void limpiarDetalle()
            {
                detalleMostrado = "";
                facturaIdActual = 0;
                panelDetalle.Visibility = Visibility.Collapsed;
                pillEstado.Visibility = Visibility.Collapsed;
                txtSinSeleccion.Visibility = Visibility.Visible;

                actualizarAcciones(null);
            }

            private void mostrarDetalle(FilaOrden fila)
            {
                try
                {
                    DataTable cabecera = gestionBD.obtenerDetalle(fila.OrdenId);

                    if (cabecera.Rows.Count == 0)
                    {
                        mostrarAviso("La orden ya no existe. Se actualizará la lista.");
                        cargarOrdenes("", true);
                        return;
                    }

                    DataRow d = cabecera.Rows[0];

                    dOrden.Text = fila.OrdenId;
                    dCliente.Text = textoCliente(d);
                    dLugar.Text = textoLugar(d);

                    string vehiculo = ("" + d["vehiculo"]).Trim();
                    dVehiculo.Text = vehiculo == "" ? "Sin vehículo asignado" : vehiculo;

                    string observaciones = ("" + d["observacion"]).Trim();
                    dObservaciones.Text = observaciones == "" ? "Sin observaciones" : observaciones;

                    dConformidad.Text = textoConformidad(d);
                    dControl.Text = textoControl(d, fila.Estado);
                    dFactura.Text = textoFactura(d);

                    llenarListas(fila.OrdenId);

                    txtPillEstado.Text = fila.Estado;
                    txtPillEstado.Foreground = fila.EstadoTexto;
                    pillEstado.Background = fila.EstadoFondo;
                    pillEstado.Visibility = Visibility.Visible;

                    txtSinSeleccion.Visibility = Visibility.Collapsed;
                    panelDetalle.Visibility = Visibility.Visible;

                    detalleMostrado = fila.OrdenId;
                    facturaIdActual = d["factura_id"] is DBNull ? 0 : Convert.ToInt32(d["factura_id"]);
                    actualizarAcciones(fila);
            }
                catch (Exception ex)
                {
                    mostrarError(ex);
                }
            }

            private void llenarListas(string ordenId)
            {
                DataTable tabla = gestionBD.listarDetalle(ordenId);
                DataTable actividadesOrden = gestionBD.listarActividades(ordenId);

                List<string> actividades = new List<string>();

                foreach (DataRow actividad in actividadesOrden.Rows)
                {
                    string marca = "• ";
                    if (Convert.ToBoolean(actividad["estado"]))
                        marca = "✓ ";

                    actividades.Add(marca + actividad["descripcion"]);
                }

                List<string> empleados = new List<string>();
                List<string> productos = new List<string>();

                foreach (DataRow fila in tabla.Rows)
                {
                    int seccion = Convert.ToInt32(fila["seccion"]);
                    string texto = "" + fila["texto"];

                    if (seccion == 2)
                        empleados.Add(texto);
                    else
                        productos.Add(texto);
                }

                if (actividades.Count == 0)
                    actividades.Add("Sin actividades registradas");
                if (empleados.Count == 0)
                    empleados.Add("Sin empleados asignados");
                if (productos.Count == 0)
                    productos.Add("Sin productos ni equipos");

                lstActividades.ItemsSource = actividades;
                lstEmpleados.ItemsSource = empleados;
                lstProductos.ItemsSource = productos;
            }

            private static string unirLineas(List<string> lineas)
            {
                return string.Join(Environment.NewLine, lineas.Where(l => l.Trim() != ""));
            }

            private static string textoCliente(DataRow d)
            {
                string empresa = ("" + d["nombre_empresa"]).Trim();
                string contacto = ("" + d["contacto"]).Trim();
                string rtn = ("" + d["identificacion_cliente"]).Trim();

                List<string> lineas = new List<string>();

                if (empresa != "")
                {
                    lineas.Add(empresa);
                    if (contacto != "")
                        lineas.Add("Contacto: " + contacto);
                }
                else if (contacto != "")
                {
                    lineas.Add(contacto);
                }

                if (rtn != "")
                    lineas.Add("RTN: " + rtn);

                return unirLineas(lineas);
            }

            private static string textoLugar(DataRow d)
            {
                string locacion = ("" + d["locacion"]).Trim();
                string tipo = ("" + d["tipo_locacion"]).Trim();
                string direccion = ("" + d["direccion"]).Trim();
                string piso = ("" + d["piso_area"]).Trim();
                string turno = ("" + d["turno"]).Trim();

                List<string> lineas = new List<string>();

                if (locacion != "")
                    lineas.Add(tipo == "" ? locacion : locacion + " (" + tipo + ")");
                if (direccion != "")
                    lineas.Add(direccion);
                if (piso != "")
                    lineas.Add("Piso o área: " + piso);
                if (turno != "")
                    lineas.Add("Turno: " + turno);

                return lineas.Count == 0 ? "Sin locación" : unirLineas(lineas);
            }

            private static string textoControl(DataRow d, string estado)
            {
                if (d["control_calidad_fecha"] == DBNull.Value)
                {
                    if (estado == "Completada")
                        return "Sin registro (orden anterior al control de calidad)";
                    if (estado == "En proceso")
                        return "Pendiente: revise las actividades para poder completar la orden";

                    return "Se hace cuando la orden está en proceso";
                }

                string texto = "Aprobado el " + Convert.ToDateTime(d["control_calidad_fecha"]).ToString("dd/MM/yyyy HH:mm")
                               + " por " + d["control_calidad_usuario"];

                string nota = ("" + d["control_calidad_nota"]).Trim();
                if (nota != "")
                    texto += ". Nota: " + nota;

                return texto;
            }

            private static string textoConformidad(DataRow d)
            {
                if ("" + d["estado"] != "Completada")
                    return "Se evalúa cuando la orden esté completada";

                if (d["conformidad_cliente"] is bool conforme)
                    return conforme ? "Conforme" : "No conforme";

                return "Sin evaluar";
            }

            private static string textoFactura(DataRow d)
            {
                if (d["factura_id"] is DBNull)
                    return "Sin factura";

                List<string> lineas = new List<string>();
                lineas.Add("Factura N.° " + Facturacion.numeroFactura(Convert.ToInt32(d["factura_id"])) + " - " + d["estado_pago"]);

                if (d["precio_facturado"] is not DBNull)
                    lineas.Add("Monto: L " + Convert.ToDecimal(d["precio_facturado"]).ToString("N2", CultureInfo.InvariantCulture));

                if (d["fecha_factura"] is DateTime fecha)
                    lineas.Add("Fecha: " + fecha.ToString("dd/MM/yyyy"));

                return unirLineas(lineas);
            }


            private void actualizarAcciones(FilaOrden? fila)
            {
                if (fila == null)
                {
                    cmbCambiarEstado.SelectedIndex = -1;
                    cmbCambiarEstado.IsEnabled = false;
                    cmbCambiarEstado.ToolTip = null;
                    btnAplicarEstado.IsEnabled = false;
                    btnCancelarOrden.IsEnabled = false;
                    btnCrearFactura.Visibility = Visibility.Collapsed;
                    btnVerFactura.Visibility = Visibility.Collapsed;
                    btnControlCalidad.Visibility = Visibility.Collapsed;
                    panelConformidad.Visibility = Visibility.Collapsed;
                    return;
                }

                btnControlCalidad.Visibility = Visibility.Collapsed;
                if (fila.Estado == "En proceso")
                    btnControlCalidad.Visibility = Visibility.Visible;

                panelConformidad.Visibility = Visibility.Collapsed;
                if (fila.Estado == "Completada")
                    panelConformidad.Visibility = Visibility.Visible;

                bool completada = fila.Estado == "Completada";
                btnCrearFactura.Visibility = completada && facturaIdActual == 0 ? Visibility.Visible : Visibility.Collapsed;
                btnVerFactura.Visibility = completada && facturaIdActual > 0 ? Visibility.Visible : Visibility.Collapsed;

                llenarEstadosPermitidos(fila);

                cmbCambiarEstado.IsEnabled = !fila.EsFinal;
                if (fila.EsFinal)
                    cmbCambiarEstado.ToolTip = "Una orden completada o cancelada ya no puede cambiar de estado.";
                else
                    cmbCambiarEstado.ToolTip = "La orden avanza paso a paso: Pendiente → En proceso → Completada (con el control de calidad).";

                btnCancelarOrden.IsEnabled = !fila.EsFinal;
                actualizarBotonAplicar();
            }

            private void controlCalidadClic(object sender, RoutedEventArgs e)
            {
                if (dgOrdenes.SelectedItem is FilaOrden fila)
                    abrirControlCalidad(fila);
            }

            private void abrirControlCalidad(FilaOrden fila)
            {
                if (fila.Estado != "En proceso")
                {
                    mostrarAviso("El control de calidad se hace con la orden en proceso. Primero cámbiela a \"En proceso\".");
                    return;
                }

                ControlCalidad ventana = new ControlCalidad(fila.OrdenId);
                ventana.Owner = this;
                ventana.ShowDialog();

                cargarOrdenes(fila.OrdenId, true);
            }

            private void conformeClic(object sender, RoutedEventArgs e)
            {
                guardarConformidad(true);
            }

            private void noConformeClic(object sender, RoutedEventArgs e)
            {
                guardarConformidad(false);
            }

            private void guardarConformidad(bool conforme)
            {
                if (dgOrdenes.SelectedItem is not FilaOrden fila)
                    return;

                try
                {
                    string mensaje;
                    bool guardado = gestionBD.registrarConformidad(fila.OrdenId, conforme, out mensaje);

                    mostrarMensaje(guardado, mensaje);

                    if (guardado)
                        mostrarDetalle(fila);
                }
                catch (Exception ex)
                {
                    mostrarError(ex);
                }
            }

            private void llenarEstadosPermitidos(FilaOrden fila)
            {
                List<string> permitidos = gestionBD.estadosSiguientes(fila.Estado);

                cmbCambiarEstado.Items.Clear();
                foreach (OpcionFiltro estado in estadosOrden)
                {
                    if (estado.id == fila.EstadoId || permitidos.Contains(estado.texto))
                        cmbCambiarEstado.Items.Add(estado);
                }

                foreach (OpcionFiltro item in cmbCambiarEstado.Items)
                {
                    if (item.id == fila.EstadoId)
                        cmbCambiarEstado.SelectedItem = item;
                }
            }

            private void actualizarBotonAplicar()
            {
                FilaOrden? fila = dgOrdenes.SelectedItem as FilaOrden;
                OpcionFiltro? nuevo = cmbCambiarEstado.SelectedItem as OpcionFiltro;

                btnAplicarEstado.IsEnabled = fila != null && !fila.EsFinal
                                             && nuevo != null && nuevo.id != fila.EstadoId;
            }

            private void cambiarEstadoSeleccionCambiada(object sender, SelectionChangedEventArgs e)
            {
                actualizarBotonAplicar();
            }

            private void aplicarEstadoClic(object sender, RoutedEventArgs e)
            {
                if (dgOrdenes.SelectedItem is not FilaOrden fila || cmbCambiarEstado.SelectedItem is not OpcionFiltro nuevo)
                    return;

                if (nuevo.id == fila.EstadoId)
                    return;

                if (nuevo.texto == "Completada")
                {
                    abrirControlCalidad(fila);
                    return;
                }

                string pregunta = "¿Cambiar la orden " + fila.OrdenId + " de \"" + fila.Estado + "\" a \"" + nuevo.texto + "\"?";

                if (nuevo.texto == "Cancelada")
                    pregunta += "\n\n" + textoCancelacion(fila.Estado);


                if (!preguntar(pregunta))
                    return;

                cambiarEstado(fila, nuevo.id);
            }

            private void cancelarOrdenClic(object sender, RoutedEventArgs e)
            {
                if (dgOrdenes.SelectedItem is not FilaOrden fila)
                    return;

                int canceladaId = 0;
                foreach (OpcionFiltro item in estadosOrden)
                {
                    if (item.texto == "Cancelada")
                        canceladaId = item.id;
                }

                if (canceladaId == 0)
                {
                    mostrarAviso("No existe el estado \"Cancelada\" en la base de datos.");
                    return;
                }

                string pregunta = "¿Desea cancelar la orden " + fila.OrdenId + "?\n\n" + textoCancelacion(fila.Estado);

                if (!preguntar(pregunta))
                    return;

                cambiarEstado(fila, canceladaId);
            }

            private string textoCancelacion(string estadoActual)
            {
                if (estadoActual == "En proceso")
                    return "La orden ya está en proceso: los productos ya se usaron y NO vuelven al inventario. La orden se conserva, pero ya no podrá cambiar de estado.";

                return "Los productos de la orden vuelven al inventario. La orden se conserva, pero ya no podrá cambiar de estado.";
            }

            private void cambiarEstado(FilaOrden fila, int estadoId)
            {
                try
                {
                    string mensaje;
                    bool guardado = gestionBD.cambiarEstado(fila.OrdenId, estadoId, out mensaje);

                    mostrarMensaje(guardado, mensaje);

                    cargarOrdenes(fila.OrdenId, true);
                }
                catch (Exception ex)
                {
                    mostrarError(ex);
                }
            }


            private void crearFacturaClic(object sender, RoutedEventArgs e)
            {
                if (dgOrdenes.SelectedItem is not FilaOrden fila)
                    return;

                Factura ventana = new Factura(fila.OrdenId);
                ventana.Owner = this;
                ventana.ShowDialog();

                cargarOrdenes(fila.OrdenId, true);
            }

            private void verFacturaClic(object sender, RoutedEventArgs e)
            {
                if (facturaIdActual <= 0)
                    return;

                FacturaDetalle ventana = new FacturaDetalle(facturaIdActual);
                ventana.Owner = this;

                if (ventana.ShowDialog() == true && dgOrdenes.SelectedItem is FilaOrden fila)
                    cargarOrdenes(fila.OrdenId, true);
            }

            private void actualizarClic(object sender, RoutedEventArgs e)
                {
                    cargarOrdenes("", true);
                }

            private void nuevaOrdenClic(object sender, RoutedEventArgs e)
            {
                DataRow? cotizacion = SeleccionarCotizacion.elegir(this, "");
                if (cotizacion == null)
                    return;

                IngresarOrden ventana = new IngresarOrden(cotizacion);
                ventana.Owner = this;
                ventana.ShowDialog();

                cargarOrdenes("", false);
            }


        }
}
