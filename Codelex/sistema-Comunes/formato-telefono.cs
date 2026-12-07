using Codelex.AccesoDatos;
using System.Globalization;
using System.Windows.Data;

namespace Codelex
{
    public class FormatoTelefono : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null)
                return "";

            return Validacion.formatoTelefono("" + value);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }
}
