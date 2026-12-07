using System.Security.Cryptography;

namespace Codelex.AccesoDatos
{
    public static class Contrasenas
    {
        private const string PREFIJO = "PBKDF2";
        private const int ITERACIONES = 100000;
        private const int LARGO_SAL = 16;
        private const int LARGO_HASH = 32;

        public static string hashear(string contrasena)
        {
            byte[] sal = RandomNumberGenerator.GetBytes(LARGO_SAL);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, ITERACIONES, HashAlgorithmName.SHA256, LARGO_HASH);

            return PREFIJO + "$" + ITERACIONES + "$" + Convert.ToBase64String(sal) + "$" + Convert.ToBase64String(hash);
        }

        public static bool esHash(string guardado)
        {
            return guardado.StartsWith(PREFIJO + "$");
        }

        public static bool verificar(string contrasena, string guardado)
        {
            if (!esHash(guardado))
                return contrasena == guardado;

            string[] partes = guardado.Split('$');
            if (partes.Length != 4)
                return false;

            int iteraciones;
            if (!int.TryParse(partes[1], out iteraciones))
                return false;

            byte[] sal = Convert.FromBase64String(partes[2]);
            byte[] esperado = Convert.FromBase64String(partes[3]);
            byte[] calculado = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, iteraciones, HashAlgorithmName.SHA256, esperado.Length);

            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
    }
}
