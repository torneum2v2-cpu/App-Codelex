using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;

namespace Codelex.AccesoDatos
{
    class DatosDocumento
    {
        public string rtn = "";
        public string empresa = "";
        public string contacto = "";
        public string apellido = "";
        public string telefono = "";
        public string correo = "";

        public int locacionId = 0;
        public string direccion = "";

        public DateTime? fecha = null;
        public DateTime? validaHasta = null;
        public string observaciones = "";
        public string descuento = "0";

        public int servicioId = 0;
        public List<int> actividadesId = new List<int>();
        public List<string> actividadesNombre = new List<string>();
        public List<string> actividadesMedida = new List<string>();

    }

    class DatosFactura
    {
        public string ordenId = "";
        public string tipoPago = "";
        public int formaPagoId = 0;
        public int cuotas = 0;
        public DateTime fecha = DateTime.Today;
    }

    class Facturacion : BaseDatos
    {
        public const decimal TASA_ISV = 0.15m;
        public const string CONTADO = "Contado";
        public const string CREDITO = "Crédito";

        public List<string> tiposPago()
        {
            List<string> tipos = new List<string>();
            tipos.Add(CONTADO);
            tipos.Add(CREDITO);
            return tipos;
        }

        public List<int> opcionesCuotas()
        {
            List<int> cuotas = new List<int>();

            for (int i = 2; i <= 24; i++)
            {
                cuotas.Add(i);
            }

            return cuotas;
        }

        public static string numeroFactura(int facturaId)
        {
            return "000-001-01-" + facturaId.ToString().PadLeft(8, '0');
        }

        public DataTable listarServiciosConActividades()
        {
            return consultar(procedimiento("sp_ListarServiciosConActividades"));
        }

        public DataTable listarActividades()
        {
            return consultar(procedimiento("sp_ListarActividades"));
        }

        public DataTable listarFormasPago()
        {
            return consultar(procedimiento("sp_ListarFormasPago"));
        }

        public DataTable obtenerOrdenFactura(string ordenId)
        {
            SqlCommand comando = procedimiento("sp_ObtenerOrdenFactura");
            comando.Parameters.AddWithValue("@orden_id", ordenId);
            return consultar(comando);
        }

        public DataTable detalleOrden(string ordenId)
        {
            SqlCommand comando = procedimiento("sp_DetalleOrdenFactura");
            comando.Parameters.AddWithValue("@orden_id", ordenId);

            DataTable tabla = consultar(comando);
            tabla.Columns.Add("tipo", typeof(string), "'Servicio'");
            tabla.Columns.Add("subtotal", typeof(decimal), "cantidad * precio_unitario");
            return tabla;
        }

        public string validarOrdenFacturable(DataTable orden)
        {
            if (orden.Rows.Count == 0)
                return "No se encontró la orden.";
            if (Convert.ToInt32(orden.Rows[0]["facturable"]) == 0)
                return "Esta orden no se puede facturar: debe estar completada y sin factura.";

            return "";
        }

        public DataTable obtenerFactura(int facturaId)
        {
            SqlCommand comando = procedimiento("sp_ObtenerFactura");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            return consultar(comando);
        }

        public DataTable detalleFactura(int facturaId)
        {
            SqlCommand comando = procedimiento("sp_DetalleFactura");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            return consultar(comando);
        }

        public DataTable cuotasFactura(int facturaId)
        {
            SqlCommand comando = procedimiento("sp_CuotasFactura");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            return consultar(comando);
        }

        public void actualizarCuotasVencidas()
        {
            consultar(procedimiento("sp_ActualizarCuotasVencidas"));
        }

        public DataTable listarAbonos(int facturaId)
        {
            SqlCommand comando = procedimiento("sp_ListarAbonosFactura");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            return consultar(comando);
        }

        public DataTable simularAbono(int facturaId, string montoTexto, decimal saldo, out string mensaje)
        {
            decimal monto;
            mensaje = validarAbono(montoTexto, saldo, out monto);

            if (mensaje != "")
                return new DataTable();

            SqlCommand comando = procedimiento("sp_SimularAbono");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            comando.Parameters.AddWithValue("@monto", monto);
            return consultar(comando);
        }

        public bool registrarAbono(int facturaId, string montoTexto, decimal saldo, out string mensaje)
        {
            decimal monto;
            mensaje = validarAbono(montoTexto, saldo, out monto);

            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_RegistrarAbono");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            comando.Parameters.AddWithValue("@monto", monto);
            comando.Parameters.AddWithValue("@fecha_abono", DateTime.Today);
            return ejecutar(comando, out mensaje);
        }

        public DataRow? elegirCuota(DataTable cuotas, DataRowView? seleccion, out string mensaje)
        {
            mensaje = "";

            if (seleccion != null)
            {
                if (Convert.ToDecimal(seleccion["saldo"]) <= 0)
                {
                    mensaje = "Esa cuota ya está pagada.";
                    return null;
                }

                return seleccion.Row;
            }

            foreach (DataRow cuota in cuotas.Rows)
            {
                if (Convert.ToDecimal(cuota["saldo"]) > 0)
                    return cuota;
            }

            mensaje = "No hay cuotas pendientes.";
            return null;
        }

        public bool saldarCuota(int cuotaId, out string mensaje)
        {
            SqlCommand comando = procedimiento("sp_SaldarCuota");
            comando.Parameters.AddWithValue("@cuota_id", cuotaId);
            comando.Parameters.AddWithValue("@fecha_pago", DateTime.Today);
            return ejecutar(comando, out mensaje);
        }

        public string validarAnulacion(string motivo)
        {
            return validarMotivo(motivo);
        }

        public bool deshacerAbono(int abonoId, string motivo, out string mensaje)
        {
            if (!Sesion.esAdministrador())
            {
                mensaje = "Solo el administrador puede deshacer abonos.";
                return false;
            }

            mensaje = validarMotivo(motivo);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_AnularAbono");
            comando.Parameters.AddWithValue("@abono_id", abonoId);
            comando.Parameters.AddWithValue("@motivo", motivo.Trim());
            return ejecutar(comando, out mensaje);
        }

        public bool anularFactura(int facturaId, string motivo, out string mensaje)
        {
            if (!Sesion.esAdministrador())
            {
                mensaje = "Solo el administrador puede anular facturas.";
                return false;
            }

            mensaje = validarAnulacion(motivo);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_AnularFactura");
            comando.Parameters.AddWithValue("@factura_id", facturaId);
            comando.Parameters.AddWithValue("@motivo", motivo.Trim());
            return ejecutar(comando, out mensaje);
        }

        public DataTable cotizarActividades(List<int> ids, List<string> medidas, out string mensaje)
        {
            mensaje = "";

            DataTable tabla = new DataTable();
            tabla.Columns.Add("actividad_id", typeof(int));
            tabla.Columns.Add("medida", typeof(decimal));

            for (int i = 0; i < ids.Count; i++)
            {
                if (medidas[i].Trim() == "")
                    continue;

                decimal medida;
                string error = validarMedida(medidas[i], out medida);

                if (error != "")
                {
                    mensaje = error;
                    continue;
                }

                tabla.Rows.Add(ids[i], medida);
            }

            if (tabla.Rows.Count == 0)
                return new DataTable();

            SqlCommand comando = procedimiento("sp_CotizarLineas");
            agregarLista(comando, "@lineas", "dbo.tipo_lista_medidas", tabla);
            return consultar(comando);
        }


        public decimal calcularIsv(decimal subtotal)
        {
            return Math.Round(subtotal * TASA_ISV, 2, MidpointRounding.AwayFromZero);
        }

        public decimal leerDescuento(string texto)
        {
            decimal porcentaje;

            if (validarDescuento(texto, out porcentaje) != "")
                return 0;

            return porcentaje;
        }

        public decimal calcularDescuento(decimal subtotal, decimal porcentaje)
        {
            return Math.Round(subtotal * porcentaje / 100, 2, MidpointRounding.AwayFromZero);
        }

        public decimal calcularCuota(decimal total, int cuotas)
        {
            if (cuotas <= 0)
                cuotas = 1;

            return Math.Round(total / cuotas, 2, MidpointRounding.AwayFromZero);
        }

        public string dinero(decimal valor)
        {
            return "L " + valor.ToString("N2", CultureInfo.InvariantCulture);
        }


        public string validarDescuento(string texto, out decimal porcentaje)
        {
            porcentaje = 0;
            texto = texto.Trim();

            if (texto == "")
                return "";
            if (!convertirDecimal(texto, out porcentaje))
                return "El descuento \"" + texto + "\" no es válido.";
            if (porcentaje < 0 || porcentaje >= 100)
                return "El descuento debe ser mayor o igual a 0 y menor que 100.";

            return "";
        }

        public string validarMedida(string texto, out decimal medida)
        {
            medida = 0;
            texto = texto.Trim();

            if (texto == "")
                return "Escriba la cantidad (m² o unidades).";
            if (!convertirDecimal(texto, out medida))
                return "La cantidad \"" + texto + "\" no es válida.";
            if (medida <= 0)
                return "La cantidad debe ser mayor que 0.";
            if (medida > 1000000)
                return "La cantidad es demasiado grande.";

            return "";
        }

        private string validarActividades(DatosDocumento datos)
        {
            if (datos.servicioId <= 0)
                return "Seleccione el servicio.";
            if (datos.actividadesId.Count == 0)
                return "Agregue al menos una actividad.";

            for (int i = 0; i < datos.actividadesId.Count; i++)
            {
                decimal medida;
                string error = validarMedida(datos.actividadesMedida[i], out medida);

                if (error != "")
                    return datos.actividadesNombre[i] + ": " + error;
            }

            return "";
        }

        private string validarCotizacion(DatosDocumento datos)
        {
            string problema = primerError(
                validarNombrePersona(datos.contacto, "El nombre del contacto", true),
                validarNombrePersona(datos.apellido, "El apellido del contacto", false),
                validarEmpresa(datos.empresa, "La empresa", false));
            if (problema != "")
                return problema;

            if (Cliente.limpiarNumero(datos.rtn) != "")
            {
                Cliente clienteBD = new Cliente();
                string rtn = Cliente.limpiarNumero(datos.rtn);
                problema = clienteBD.validarIdentificacion(clienteBD.tipoPorLongitud(rtn), rtn);

                if (problema != "")
                    return problema;
            }
            if (datos.telefono.Trim() == "" && datos.correo.Trim() == "")
                return "Escriba un teléfono o un correo del cliente.";

            problema = primerError(
                validarTelefono(datos.telefono, false),
                validarCorreo(datos.correo, false, 50),
                validarDireccion(datos.direccion, 80));
            if (problema != "")
                return problema;

            if (!datos.fecha.HasValue)
                return "Seleccione la fecha.";
            if (!datos.validaHasta.HasValue)
                return "Seleccione hasta cuándo es válida la cotización.";
            if (datos.validaHasta.Value < datos.fecha.Value)
                return "La fecha de validez no puede ser anterior a la fecha de la cotización.";

            if (datos.observaciones.Trim().Length > 200)
                return "Las observaciones no pueden tener más de 200 caracteres.";

            decimal porcentaje;
            string errorDescuento = validarDescuento(datos.descuento, out porcentaje);
            if (errorDescuento != "")
                return errorDescuento;

            return validarActividades(datos);
        }

        public string validarAbono(string texto, decimal saldo, out decimal monto)
        {
            monto = 0;
            texto = texto.Trim().Replace(",", "");

            if (texto == "")
                return "Escriba el monto del abono.";
            if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out monto))
                return "El monto no es válido.";
            if (monto <= 0)
                return "El abono debe ser mayor que 0.";
            if (monto > saldo)
                return "El abono no puede ser mayor que el saldo pendiente (" + dinero(saldo) + ").";

            return "";
        }

        private string validarFactura(DatosFactura datos)
        {
            if (datos.ordenId.Trim() == "")
                return "No se indicó la orden a facturar.";
            if (datos.tipoPago != CONTADO && datos.tipoPago != CREDITO)
                return "Seleccione si es al contado o a crédito.";
            if (datos.formaPagoId <= 0)
                return "Seleccione el método de pago.";
            if (datos.tipoPago == CREDITO && (datos.cuotas < 2 || datos.cuotas > 24))
                return "Seleccione el número de cuotas.";

            return "";
        }


        public bool guardarCotizacion(DatosDocumento datos, out string mensaje, out string cotizacionId)
        {
            cotizacionId = "";

            mensaje = validarCotizacion(datos);
            if (mensaje != "")
                return false;

            SqlCommand comando = procedimiento("sp_InsertarCotizacion");
            comando.Parameters.AddWithValue("@identificacion_cliente", Cliente.limpiarNumero(datos.rtn));
            comando.Parameters.AddWithValue("@nombre_empresa", datos.empresa.Trim());
            comando.Parameters.AddWithValue("@nombre_cliente", datos.contacto.Trim());
            comando.Parameters.AddWithValue("@apellido_cliente", datos.apellido.Trim());
            comando.Parameters.AddWithValue("@telefono_cliente", normalizarTelefono(datos.telefono));
            comando.Parameters.AddWithValue("@correo_cliente", datos.correo.Trim());

            if (datos.locacionId > 0)
                comando.Parameters.AddWithValue("@locacion_id", datos.locacionId);
            else
                comando.Parameters.AddWithValue("@locacion_id", DBNull.Value);

            comando.Parameters.AddWithValue("@direccion", datos.direccion.Trim());
            comando.Parameters.AddWithValue("@fecha_cotizacion", datos.fecha.Value);
            comando.Parameters.AddWithValue("@valida_hasta", datos.validaHasta.Value);
            comando.Parameters.AddWithValue("@observacion", datos.observaciones.Trim());

            comando.Parameters.AddWithValue("@servicio_id", datos.servicioId);
            agregarLista(comando, "@lineas", "dbo.tipo_lista_medidas", tablaDeMedidas(datos));
            comando.Parameters.AddWithValue("@porcentaje_descuento", leerDescuento(datos.descuento));

            SqlParameter idParametro = new SqlParameter("@cotizacion_id", SqlDbType.VarChar, 50);
            idParametro.Direction = ParameterDirection.Output;
            comando.Parameters.Add(idParametro);

            bool guardada = ejecutar(comando, out mensaje);

            if (guardada)
            {
                cotizacionId = "" + idParametro.Value;
                mensaje = "Cotización " + cotizacionId + " registrada correctamente.";
            }

            return guardada;
        }

        public bool guardarFactura(DatosFactura datos, out string mensaje, out int facturaId)
        {
            facturaId = 0;

            mensaje = new GestionOrdenesBD().validarAcceso(datos.ordenId);
            if (mensaje != "")
                return false;

            mensaje = validarFactura(datos);
            if (mensaje != "")
                return false;

            int cuotas = 1;
            if (datos.tipoPago == CREDITO)
                cuotas = datos.cuotas;

            SqlCommand comando = procedimiento("sp_InsertarFactura");
            comando.Parameters.AddWithValue("@orden_id", datos.ordenId.Trim());
            comando.Parameters.AddWithValue("@fecha_factura", datos.fecha);
            comando.Parameters.AddWithValue("@forma_pago_id", datos.formaPagoId);
            comando.Parameters.AddWithValue("@numero_cuotas", cuotas);

            SqlParameter idParametro = new SqlParameter("@factura_id", SqlDbType.Int);
            idParametro.Direction = ParameterDirection.Output;
            comando.Parameters.Add(idParametro);

            bool guardada = ejecutar(comando, out mensaje);

            if (guardada)
            {
                facturaId = Convert.ToInt32(idParametro.Value);
                mensaje = "Factura " + numeroFactura(facturaId) + " registrada correctamente.";
            }

            return guardada;
        }


        private DataTable tablaDeMedidas(DatosDocumento datos)
        {
            DataTable tabla = new DataTable();
            tabla.Columns.Add("actividad_id", typeof(int));
            tabla.Columns.Add("medida", typeof(decimal));

            for (int i = 0; i < datos.actividadesId.Count; i++)
            {
                decimal medida;
                validarMedida(datos.actividadesMedida[i], out medida);
                tabla.Rows.Add(datos.actividadesId[i], medida);
            }

            return tabla;
        }
    }
}