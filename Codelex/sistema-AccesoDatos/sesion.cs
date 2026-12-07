namespace Codelex.AccesoDatos
{
    public enum NivelAcceso
    {
        SinRol = 0,
        Medio = 2,
        Avanzado = 3
    }

    public static class Sesion
    {
        public static int UsuarioId { get; private set; }
        public static int EmpleadoId { get; private set; }
        public static string NombreUsuario { get; private set; } = "";
        public static string NombreCompleto { get; private set; } = "";
        public static string Rol { get; private set; } = "";
        public static NivelAcceso Nivel { get; private set; } = NivelAcceso.SinRol;

        public static string Iniciales
        {
            get
            {
                string[] partes = NombreCompleto.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (partes.Length >= 2)
                    return (partes[0][0].ToString() + partes[1][0]).ToUpper();
                if (partes.Length == 1)
                    return partes[0][0].ToString().ToUpper();

                if (NombreUsuario.Length > 0)
                    return NombreUsuario[0].ToString().ToUpper();

                return "?";
            }
        }

        public static void iniciar(Usuario usuario)
        {
            UsuarioId = usuario.UsuarioId;
            EmpleadoId = usuario.EmpleadoId;
            NombreUsuario = usuario.NombreUsuario;
            NombreCompleto = usuario.NombreCompleto;
            Rol = usuario.Rol;
            Nivel = nivelDe(usuario.Rol);
        }

        public static void cerrar()
        {
            UsuarioId = 0;
            EmpleadoId = 0;
            NombreUsuario = "";
            NombreCompleto = "";
            Rol = "";
            Nivel = NivelAcceso.SinRol;
        }

        public static bool permite(NivelAcceso minimo)
        {
            return Nivel != NivelAcceso.SinRol && Nivel >= minimo;
        }

        public static bool esAdministrador()
        {
            return Nivel == NivelAcceso.Avanzado;
        }

        public static bool puedeGestionarOrden(int supervisorId)
        {
            if (esAdministrador())
                return true;

            return Nivel == NivelAcceso.Medio && EmpleadoId > 0 && supervisorId == EmpleadoId;
        }

        private static NivelAcceso nivelDe(string rol)
        {
            string texto = rol.Trim().ToLowerInvariant();

            if (texto.Contains("avanzado"))
                return NivelAcceso.Avanzado;
            if (texto.Contains("medio"))
                return NivelAcceso.Medio;
            return NivelAcceso.SinRol;
        }
    }
}