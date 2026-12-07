using Codelex.AccesoDatos;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class VentanaPrincipal : VentanaCodelex
    {
        private const string TELEFONO_SOPORTE = "32449022";
        private const int MAXIMO_INTENTOS = 3;

        private int intentosFallidos = 0;

        public VentanaPrincipal()
        {
            InitializeComponent();
            Loaded += (_, _) => txtUser.Focus();
        }

        private void mostrarContrasenaCambiado(object sender, RoutedEventArgs e)
        {
            if (btnShowPassword.IsChecked == true)
            {
                txtPasswordVisible.Text = txtPassword.Password;
                txtPassword.Visibility = Visibility.Collapsed;
                txtPasswordVisible.Visibility = Visibility.Visible;
                txtPasswordVisible.Focus();
                txtPasswordVisible.CaretIndex = txtPasswordVisible.Text.Length;
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;
                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;
                txtPassword.Focus();
            }
        }

        private string contrasenaEscrita()
        {
            if (btnShowPassword.IsChecked == true)
                return txtPasswordVisible.Text;

            return txtPassword.Password;
        }

        private void iniciarSesionClic(object sender, RoutedEventArgs e)
        {
            txtError.Visibility = Visibility.Collapsed;

            string usuario = txtUser.Text.Trim();
            string password = contrasenaEscrita();

            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrEmpty(password))
            {
                mostrarError("Escribe tu usuario y tu contraseña para continuar.");
                return;
            }

            try
            {
                Usuario usuarioDAL = new Usuario();

                bool esValido = usuarioDAL.validarLogin(usuario, password);

                if (esValido)
                {
                    intentosFallidos = 0;

                    if (usuarioDAL.DebeCambiarContrasena)
                    {
                        MensajeCodelex.mostrar(this, "Cambiar contraseña",
                            "Tu contraseña es temporal. Crea una nueva para continuar.", true);
                        new NuevaContra(usuarioDAL.CorreoEmpleado).Show();
                        Close();
                        return;
                    }

                    bool recordar = chkRemember.IsChecked == true;

                    if (CuentasRecordadas.existe(usuarioDAL.NombreUsuario))
                    {
                        if (recordar)
                            CuentasRecordadas.guardar(usuarioDAL.NombreUsuario, usuarioDAL.NombreCompleto, password);

                        Sesion.iniciar(usuarioDAL);
                        new Menu().Show();
                        Close();
                        return;
                    }
                    
                    VerificarTelefono verificacion = new VerificarTelefono(usuarioDAL, recordar, password);
                    verificacion.Show();
                    Close(); 
                    
                }
                else
                {
                    intentosFallidos++;

                    if (intentosFallidos >= MAXIMO_INTENTOS)
                    {
                        MensajeCodelex.mostrar(this, "Acceso bloqueado",
                            "Fallaste " + MAXIMO_INTENTOS + " intentos. Por seguridad el programa se cerrará.", false);
                        Application.Current.Shutdown();
                        return;
                    }

                    int restantes = MAXIMO_INTENTOS - intentosFallidos;
                    mostrarError(usuarioDAL.MensajeLogin + " Te quedan " + restantes + " intentos.");
                }
            }
            catch (Exception ex)
            {
                mostrarError("Error al conectar con la base de datos: " + ex.Message);
            }
        }

        private void mostrarError(string message)
        {
            txtError.Text = message;
            txtError.Visibility = Visibility.Visible;
        }

        private void olvidoContrasenaClic(object sender, RoutedEventArgs e)
        {
            IngresarCorreo con = new IngresarCorreo();
            con.Show();
            Close();
        }

        private void solicitarAccesoClic(object sender, RoutedEventArgs e)
        {
            string mensaje = "Para solicitar acceso comuníquese con el soporte de Codelex:\n\nTeléfono: "
                             + Validacion.formatoTelefono(TELEFONO_SOPORTE);

            MensajeCodelex.mostrar(this, "Solicitar acceso", mensaje, true);
        }
    }
}