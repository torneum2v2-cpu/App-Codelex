using DSInternals.Win32.WebAuthn;
using DSInternals.Win32.WebAuthn.COSE;
using DSInternals.Win32.WebAuthn.FIDO;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;

namespace Codelex.AccesoDatos
{
    public class Usuario : BaseDatos
    {
        private const string SITIO_CODELEX = "codelex.hn";
        public int EmpleadoId { get; set; }
        public string Rol { get; set; } = "";

        public int UsuarioId { get; set; }
        public string NombreUsuario { get; set; } = "";
        public string NombreCompleto { get; set; } = "";
        public bool TieneLlave { get; set; }
        public byte[] LlaveId { get; set; } = new byte[0];
        public byte[] LlavePublica { get; set; } = new byte[0];

        public string MensajeLogin { get; private set; } = "";

        public bool DebeCambiarContrasena { get; private set; }

        public string CorreoEmpleado { get; private set; } = "";

        public bool validarLogin(string usuario, string password)
        {
            MensajeLogin = "Usuario o contraseña incorrectos. Revisa los datos e inténtalo de nuevo.";
            DebeCambiarContrasena = false;

            SqlCommand comando = procedimiento("sp_ObtenerUsuarioLogin");
            comando.Parameters.AddWithValue("@usuario", usuario);
            DataTable tabla = consultar(comando);

            if (tabla.Rows.Count == 0)
                return false;

            DataRow fila = tabla.Rows[0];

            if (Convert.ToInt32(fila["bloqueado"]) == 1)
            {
                MensajeLogin = "La cuenta está bloqueada por intentos fallidos. Intenta de nuevo en "
                               + fila["minutos_bloqueo"] + " minutos.";
                return false;
            }

            string claveGuardada = "" + fila["contrasena_hash"];
            if (!Contrasenas.verificar(password, claveGuardada))
            {
                registrarIntentoFallido(usuario);
                return false;
            }

            if (!Convert.ToBoolean(fila["estado_usuario"]) || !Convert.ToBoolean(fila["estado_empleado"]))
            {
                MensajeLogin = "Tu usuario está desactivado. Comunícate con el administrador.";
                return false;
            }

            if (("" + fila["rol"]).Trim() == "")
            {
                MensajeLogin = "Tu cargo no tiene acceso al sistema. Comunícate con el administrador.";
                return false;
            }

            int idEncontrado = Convert.ToInt32(fila["usuario_id"]);
            if (!Contrasenas.esHash(claveGuardada))
                guardarHash(idEncontrado, password);

            limpiarIntentos(usuario);

            UsuarioId = idEncontrado;
            EmpleadoId = Convert.ToInt32(fila["empleado_id"]);
            Rol = "" + fila["rol"];
            NombreUsuario = "" + fila["usuario"];
            NombreCompleto = fila["nombre_empleado"] + " " + fila["apellido_empleado"];
            CorreoEmpleado = "" + fila["correo_empleado"];
            DebeCambiarContrasena = Convert.ToBoolean(fila["cambiar_contrasena"]);
            TieneLlave = fila["passkey_id"] != DBNull.Value;

            if (TieneLlave)
            {
                LlaveId = (byte[])fila["passkey_id"];
                LlavePublica = (byte[])fila["passkey_clave"];
            }

            MensajeLogin = "";
            return true;
        }

        private void registrarIntentoFallido(string usuario)
        {
            SqlCommand comando = procedimiento("sp_RegistrarIntentoFallido");
            comando.Parameters.AddWithValue("@usuario", usuario);

            string mensaje;
            if (ejecutar(comando, out mensaje))
                MensajeLogin = "Demasiados intentos fallidos. La cuenta quedó bloqueada por 15 minutos.";
        }

        private void limpiarIntentos(string usuario)
        {
            SqlCommand comando = procedimiento("sp_LimpiarIntentosLogin");
            comando.Parameters.AddWithValue("@usuario", usuario);

            string mensajeIgnorado;
            ejecutar(comando, out mensajeIgnorado);
        }

        private void guardarHash(int usuarioId, string password)
        {
            SqlCommand comando = procedimiento("sp_CambiarContrasena");
            comando.Parameters.AddWithValue("@usuario_id", usuarioId);
            comando.Parameters.AddWithValue("@nuevo_hash", Contrasenas.hashear(password));

            string mensajeIgnorado;
            ejecutar(comando, out mensajeIgnorado);
        }

        public async Task<string> registrarLlave(IntPtr ventana)
        {
            RelyingPartyInformation sitio = new RelyingPartyInformation()
            {
                Id = SITIO_CODELEX,
                Name = "Codelex"
            };

            UserInformation datosUsuario = new UserInformation()
            {
                Id = BitConverter.GetBytes(UsuarioId),
                Name = NombreUsuario,
                DisplayName = NombreCompleto
            };

            byte[] reto = RandomNumberGenerator.GetBytes(32);
            WebAuthnApi api = new WebAuthnApi();
            AttestationPublicKeyCredential respuesta;

            try
            {
                respuesta = await api.AuthenticatorMakeCredentialAsync(sitio, datosUsuario, reto,
                    UserVerificationRequirement.Required,
                    AuthenticatorAttachment.CrossPlatform,
                    pubKeyCredParams: new Algorithm[] { Algorithm.ES256 },
                    credentialHints: pedirTelefono(),
                    windowHandle: new WindowHandle(ventana));
            }
            catch (Exception ex)
            {
                return "No se pudo registrar el teléfono. " + ex.Message;
            }

            string error = comprobarRegistro(respuesta, reto);
            if (error != "")
                return error;

            AttestedCredentialData llave = leerDatosRegistro(respuesta)!.AttestedCredentialData!;
            string mensaje;
            if (!guardarLlave(llave.CredentialId.ToArray(), llave.CredentialPublicKey.ToArray(), out mensaje))
                return mensaje;

            return "";
        }

        public async Task<string> verificarLlave(IntPtr ventana)
        {
            List<PublicKeyCredentialDescriptor> permitidas = new List<PublicKeyCredentialDescriptor>();
            permitidas.Add(new PublicKeyCredentialDescriptor(LlaveId));

            byte[] reto = RandomNumberGenerator.GetBytes(32);
            WebAuthnApi api = new WebAuthnApi();
            AssertionPublicKeyCredential respuesta;

            try
            {
                respuesta = await api.AuthenticatorGetAssertionAsync(SITIO_CODELEX, reto,
                    UserVerificationRequirement.Required,
                    AuthenticatorAttachment.CrossPlatform,
                    allowCredentials: permitidas,
                    credentialHints: pedirTelefono(),
                    windowHandle: new WindowHandle(ventana));
            }
            catch (Exception ex)
            {
                return "No se pudo verificar con el teléfono. " + ex.Message;
            }

            return comprobarInicio(respuesta, reto);
        }

        private string comprobarRegistro(AttestationPublicKeyCredential respuesta, byte[] reto)
        {
            AuthenticatorData? datos = leerDatosRegistro(respuesta);
            if (respuesta.Response == null || datos == null)
                return "La respuesta del teléfono no es válida.";

            string error = comprobarDatos(datos, respuesta.Response.ClientDataJson, "webauthn.create", reto);
            if (error != "")
                return error;

            if (datos.AttestedCredentialData == null)
                return "El teléfono no envió la llave de acceso.";

            CredentialPublicKey clave = new CredentialPublicKey(datos.AttestedCredentialData.CredentialPublicKey.ToArray());
            if (clave.Algorithm != Algorithm.ES256)
                return "El tipo de llave del teléfono no es compatible.";

            return "";
        }

        private AuthenticatorData? leerDatosRegistro(AttestationPublicKeyCredential respuesta)
        {
            if (respuesta.Response == null)
                return null;

            if (respuesta.Response.AuthenticatorData != null)
                return AuthenticatorData.Parse(respuesta.Response.AuthenticatorData);

            if (respuesta.Response.AttestationObject == null)
                return null;

            CborReader lector = new CborReader(respuesta.Response.AttestationObject);
            int? campos = lector.ReadStartMap();

            for (int i = 0; i < campos; i++)
            {
                string nombre = lector.ReadTextString();
                if (nombre == "authData")
                    return AuthenticatorData.Parse(lector.ReadByteString());

                lector.SkipValue();
            }

            return null;
        }

        private string comprobarInicio(AssertionPublicKeyCredential respuesta, byte[] reto)
        {
            AuthenticatorAssertionResponse? datos = respuesta.Response;
            if (datos == null || datos.AuthenticatorDataParsed == null || datos.AuthenticatorData == null
                || datos.ClientData == null || datos.Signature == null || respuesta.RawId == null)
                return "La respuesta del teléfono no es válida.";

            string error = comprobarDatos(datos.AuthenticatorDataParsed, datos.ClientDataJson, "webauthn.get", reto);
            if (error != "")
                return error;

            if (!CryptographicOperations.FixedTimeEquals(respuesta.RawId, LlaveId))
                return "Ese teléfono no es el que está registrado para este usuario.";

            byte[] resumenCliente = SHA256.HashData(datos.ClientData);
            byte[] firmado = new byte[datos.AuthenticatorData.Length + resumenCliente.Length];
            datos.AuthenticatorData.CopyTo(firmado, 0);
            resumenCliente.CopyTo(firmado, datos.AuthenticatorData.Length);

            CredentialPublicKey clave = new CredentialPublicKey(LlavePublica);
            if (clave.ECDsa == null || !clave.ECDsa.VerifyData(firmado, datos.Signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
                return "La respuesta del teléfono no es válida.";

            return "";
        }

        private string comprobarDatos(AuthenticatorData datos, string? json, string tipo, byte[] reto)
        {
            if (json == null || datos.RelyingPartyIdHash == null)
                return "La respuesta del teléfono no es válida.";

            if (!datos.UserVerified)
                return "El teléfono no confirmó tu identidad con Face ID, huella o reconocimiento facial.";

            byte[] resumenSitio = SHA256.HashData(Encoding.UTF8.GetBytes(SITIO_CODELEX));
            if (!CryptographicOperations.FixedTimeEquals(datos.RelyingPartyIdHash, resumenSitio))
                return "La respuesta del teléfono no es para Codelex.";

            CollectedClientData cliente = CollectedClientData.FromJson(json);
            if (cliente.Type != tipo || cliente.Challenge == null || !CryptographicOperations.FixedTimeEquals(cliente.Challenge, reto))
                return "La respuesta del teléfono no es válida.";

            return "";
        }

        private string[]? pedirTelefono()
        {
            if (WebAuthnApi.IsPublicKeyCredentialHintSupported)
                return new string[] { "hybrid" };

            return null;
        }

        private bool guardarLlave(byte[] llaveId, byte[] llavePublica, out string mensaje)
        {
            SqlCommand comando = procedimiento("sp_GuardarPasskey");
            comando.Parameters.AddWithValue("@usuario_id", UsuarioId);
            comando.Parameters.AddWithValue("@passkey_id", llaveId);
            comando.Parameters.AddWithValue("@passkey_clave", llavePublica);

            if (!ejecutar(comando, out mensaje))
                return false;

            TieneLlave = true;
            LlaveId = llaveId;
            LlavePublica = llavePublica;
            return true;
        }

        public string validarContras(string contra, string contra2)
        {
            if (contra != contra2)
                return "Las contraseñas ingresadas deben de coincidir entre sí";

            return validarContrasena(contra, "");
        }

        public bool cambiarContrasena(string correo, string contra, string contra2, out string mensaje)
        {
            mensaje = validarContras(contra, contra2);
            if (mensaje != "")
                return false;

            if (correo.Trim() == "")
            {
                mensaje = "No se encontró el correo de la cuenta.";
                return false;
            }

            SqlCommand comando = procedimiento("sp_CambiarContrasenaPorCorreo");
            comando.Parameters.AddWithValue("@correo", correo.Trim());
            comando.Parameters.AddWithValue("@contrasena_hash", Contrasenas.hashear(contra));

            return ejecutar(comando, out mensaje);
        }

    }
}
