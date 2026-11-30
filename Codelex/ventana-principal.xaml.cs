using Codelex.AccesoDatos;
using System.Windows;
using System.Windows.Input;

namespace Codelex
{
    public partial class VentanaPrincipal : VentanaCodelex
    {
        private const string TELEFONO_SOPORTE = "32449022";
        private const int MAXIMO_INTENTOS = 3;

        // Intentos fallidos seguidos en esta ventana; al llegar al máximo el programa se cierra.
        private int intentosFallidos = 0;

        /// <summary>
        /// Inicializa la ventana y prepara sus controles.
        /// </summary>
        public VentanaPrincipal()
        {
            InitializeComponent();
            Loaded += (_, _) => txtUser.Focus();
        }

        /// <summary>
        /// Atiende el cambio de mostrar contraseña.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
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

        /// <summary>
        /// Devuelve la contraseña que el usuario escribió, esté visible u oculta.
        /// </summary>
        /// <returns>Contraseña escrita.</returns>
        private string contrasenaEscrita()
        {
            if (btnShowPassword.IsChecked == true)
                return txtPasswordVisible.Text;

            return txtPassword.Password;
        }

        /// <summary>
        /// Atiende el clic de iniciar sesión.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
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

                    // Contraseña temporal (por ejemplo la del usuario inicial): hay que cambiarla antes de entrar.
                    if (usuarioDAL.DebeCambiarContrasena)
                    {
                        MensajeCodelex.mostrar(this, "Cambiar contraseña",
                            "Tu contraseña es temporal. Crea una nueva para continuar.", true);
                        new NuevaContra(usuarioDAL.CorreoEmpleado).Show();
                        Close();
                        return;
                    }

                    bool recordar = chkRemember.IsChecked == true;

                    // Cuenta ya recordada en este equipo: entra directo, sin verificar con el teléfono.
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

        /// <summary>
        /// Muestra un mensaje con el error ocurrido.
        /// </summary>
        /// <param name="message">Mensaje a mostrar.</param>
        private void mostrarError(string message)
        {
            txtError.Text = message;
            txtError.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Atiende el clic de olvido contraseña.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void olvidoContrasenaClic(object sender, RoutedEventArgs e)
        {
            IngresarCorreo con = new IngresarCorreo();
            con.Show();
            Close();
        }

        /// <summary>
        /// Atiende el clic de solicitar acceso.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void solicitarAccesoClic(object sender, RoutedEventArgs e)
        {
            string mensaje = "Para solicitar acceso comuníquese con el soporte de Codelex:\n\nTeléfono: "
                             + Validacion.formatoTelefono(TELEFONO_SOPORTE);

            MensajeCodelex.mostrar(this, "Solicitar acceso", mensaje, true);
        }
    }
}