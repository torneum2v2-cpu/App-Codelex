using Codelex.AccesoDatos;
using System;
using System.Data;
using System.Windows;
using System.Windows.Input;

namespace Codelex.FacturasCotizaciones
{
    public partial class RegistrarAbono : VentanaCodelex
    {
        Facturacion facturaBD = new Facturacion();

        int facturaId;
        decimal saldo;

        public RegistrarAbono(int facturaId, decimal saldo)
        {
            InitializeComponent();
            tituloMensajes = "Abonos";

            this.facturaId = facturaId;
            this.saldo = saldo;

            txtMonto.MaxLength = 12;
            lblSaldo.Text = facturaBD.dinero(saldo);
            Loaded += ventanaCargada;
        }

        private void ventanaCargada(object sender, RoutedEventArgs e)
        {
            try
            {
                txtMonto.Focus();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void simularClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;
                DataTable cuotas = facturaBD.simularAbono(facturaId, txtMonto.Text, saldo, out mensaje);

                dgSimulacion.ItemsSource = cuotas.DefaultView;

                if (mensaje != "")
                    aviso(mensaje);
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        private void montoTeclaPresionada(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                simularClic(sender, e);
        }

        private void registrarClic(object sender, RoutedEventArgs e)
        {
            try
            {
                string mensaje;
                bool registrado = facturaBD.registrarAbono(facturaId, txtMonto.Text, saldo, out mensaje);

                mostrarMensaje(registrado, mensaje);

                if (registrado)
                {
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }


        protected override void salirClic(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

    }
}
