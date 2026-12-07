using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;

namespace Codelex.AccesoDatos
{
    class AsistenciaBD : BaseDatos
    {
        public const int MAXIMO_FILAS = 5000;
        public const int MAXIMO_MESES_ATRAS = 24;
        private const long MAXIMO_BYTES = 2 * 1024 * 1024;
        private const int MINUTOS_MINIMOS = 15;
        private const int HORAS_MAXIMAS = 16;
        private static readonly string[] FORMATOS_FECHA = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };
        private static readonly string[] FORMATOS_HORA = { "hh\\:mm", "h\\:mm", "hh\\:mm\\:ss" };

        public string textoPlantilla()
        {
            StringBuilder texto = new StringBuilder();

            texto.AppendLine("identidad;fecha;entrada;salida");
            texto.AppendLine("0801199105010;02/11/2026;08:00;17:00");
            texto.AppendLine("0801199105010;03/11/2026;08:00;16:30");
            texto.AppendLine("0501198800233;02/11/2026;07:30;16:00");
            texto.AppendLine("0501198800233;03/11/2026;08:00;12:00");

            return texto.ToString();
        }

        public DataTable crearTablaVista()
        {
            DataTable tabla = new DataTable();

            tabla.Columns.Add("fila", typeof(int));
            tabla.Columns.Add("identidad", typeof(string));
            tabla.Columns.Add("empleado", typeof(string));
            tabla.Columns.Add("fecha", typeof(DateTime));
            tabla.Columns.Add("entrada", typeof(string));
            tabla.Columns.Add("salida", typeof(string));
            tabla.Columns.Add("horas", typeof(decimal));
            tabla.Columns.Add("estado", typeof(string));
            tabla.Columns.Add("valida", typeof(bool));

            return tabla;
        }

        public string leerArchivo(string ruta, DataTable tabla)
        {
            tabla.Rows.Clear();

            if (!ruta.ToLower().EndsWith(".csv"))
                return "El archivo debe ser de tipo .csv.";

            FileInfo informacion = new FileInfo(ruta);
            if (!informacion.Exists)
                return "No se encontró el archivo.";
            if (informacion.Length == 0)
                return "El archivo está vacío.";
            if (informacion.Length > MAXIMO_BYTES)
                return "El archivo es demasiado grande (máximo 2 MB).";

            string contenido = File.ReadAllText(ruta, Encoding.UTF8);
            if (contenido.Contains('\0'))
                return "El archivo no es un CSV de texto.";

            List<string> lineas = new List<string>();
            foreach (string linea in contenido.Split('\n'))
            {
                if (linea.Trim() != "")
                    lineas.Add(linea.Trim());
            }

            if (lineas.Count == 0)
                return "El archivo está vacío.";

            char separador = detectarSeparador(lineas[0]);
            string problema = revisarEncabezado(lineas[0], separador);
            if (problema != "")
                return problema;

            if (lineas.Count == 1)
                return "El archivo solo tiene el encabezado: no hay asistencias para importar.";
            if (lineas.Count - 1 > MAXIMO_FILAS)
                return "El archivo tiene más de " + MAXIMO_FILAS + " filas. Divídalo en varios archivos.";

            for (int i = 1; i < lineas.Count; i++)
            {
                agregarFila(tabla, i, lineas[i].Split(separador));
            }

            marcarRepetidas(tabla);
            return "";
        }

        private char detectarSeparador(string encabezado)
        {
            if (encabezado.Contains(';'))
                return ';';
            if (encabezado.Contains('\t'))
                return '\t';

            return ',';
        }

        private string revisarEncabezado(string encabezado, char separador)
        {
            string[] esperado = { "identidad", "fecha", "entrada", "salida" };
            string[] columnas = encabezado.Replace("\uFEFF", "").Split(separador);
            string mensaje = "La primera línea debe ser el encabezado: identidad;fecha;entrada;salida";

            if (columnas.Length != esperado.Length)
                return mensaje;

            for (int i = 0; i < esperado.Length; i++)
            {
                string nombre = limpiarCelda(columnas[i]).ToLower().Replace("hora_", "").Replace("hora ", "");
                if (nombre != esperado[i])
                    return mensaje;
            }

            return "";
        }

        private string limpiarCelda(string texto)
        {
            return texto.Trim().Trim('"').Trim();
        }

        private void agregarFila(DataTable tabla, int numero, string[] celdas)
        {
            DataRow fila = tabla.NewRow();
            fila["fila"] = numero + 1;
            fila["empleado"] = "";
            fila["entrada"] = "";
            fila["salida"] = "";
            fila["horas"] = 0m;
            fila["valida"] = false;

            if (celdas.Length != 4)
            {
                fila["identidad"] = "";
                fila["estado"] = "La fila debe tener 4 columnas: identidad, fecha, entrada y salida.";
                tabla.Rows.Add(fila);
                return;
            }

            string identidad = limpiarCelda(celdas[0]).Replace("-", "").Replace(" ", "");

            if (identidad.Length == 12 && sonDigitos(identidad))
                identidad = identidad.PadLeft(13, '0');

            fila["identidad"] = identidad;
            fila["entrada"] = limpiarCelda(celdas[2]);
            fila["salida"] = limpiarCelda(celdas[3]);

            DateTime fecha;
            TimeSpan entrada;
            TimeSpan salida;

            string problema = revisarFila(identidad, limpiarCelda(celdas[1]), limpiarCelda(celdas[2]),
                                          limpiarCelda(celdas[3]), out fecha, out entrada, out salida);

            if (problema == "")
            {
                fila["fecha"] = fecha;
                fila["horas"] = Math.Round((decimal)(salida - entrada).TotalHours, 2);
                fila["estado"] = "Pendiente de revisar";
            }
            else
            {
                fila["estado"] = problema;
            }

            tabla.Rows.Add(fila);
        }

        public string revisarFila(string identidad, string fechaTexto, string entradaTexto, string salidaTexto,
                                  out DateTime fecha, out TimeSpan entrada, out TimeSpan salida)
        {
            entrada = TimeSpan.Zero;
            salida = TimeSpan.Zero;

            string problema = validarIdentidad(identidad, true);
            if (problema != "")
            {
                fecha = DateTime.MinValue;
                return problema;
            }

            if (!DateTime.TryParseExact(fechaTexto, FORMATOS_FECHA, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha))
                return "La fecha no es válida. Use dd/MM/yyyy (por ejemplo 02/11/2026).";
            if (fecha.Date > DateTime.Today)
                return "La fecha no puede ser futura.";
            if (fecha.Date < DateTime.Today.AddMonths(-MAXIMO_MESES_ATRAS))
                return "La fecha es demasiado antigua (máximo " + MAXIMO_MESES_ATRAS + " meses atrás).";

            if (!TimeSpan.TryParseExact(entradaTexto, FORMATOS_HORA, CultureInfo.InvariantCulture, out entrada))
                return "La hora de entrada no es válida. Use HH:mm (por ejemplo 08:00).";
            if (!TimeSpan.TryParseExact(salidaTexto, FORMATOS_HORA, CultureInfo.InvariantCulture, out salida))
                return "La hora de salida no es válida. Use HH:mm (por ejemplo 17:00).";

            if (salida <= entrada)
                return "La salida debe ser después de la entrada.";
            if ((salida - entrada).TotalMinutes < MINUTOS_MINIMOS)
                return "La jornada es demasiado corta (mínimo " + MINUTOS_MINIMOS + " minutos).";
            if ((salida - entrada).TotalHours > HORAS_MAXIMAS)
                return "La jornada no puede durar más de " + HORAS_MAXIMAS + " horas.";

            return "";
        }

        private void marcarRepetidas(DataTable tabla)
        {
            List<string> vistas = new List<string>();

            foreach (DataRow fila in tabla.Rows)
            {
                if ("" + fila["estado"] != "Pendiente de revisar")
                    continue;

                string clave = fila["identidad"] + "|" + ((DateTime)fila["fecha"]).ToString("yyyyMMdd");

                if (vistas.Contains(clave))
                    fila["estado"] = "Esa persona ya aparece ese día en el archivo.";
                else
                    vistas.Add(clave);
            }
        }

        private DataTable armarLista(DataTable tabla, bool soloPendientes)
        {
            DataTable lista = new DataTable();

            lista.Columns.Add("fila", typeof(int));
            lista.Columns.Add("identidad", typeof(string));
            lista.Columns.Add("fecha", typeof(DateTime));
            lista.Columns.Add("hora_entrada", typeof(TimeSpan));
            lista.Columns.Add("hora_salida", typeof(TimeSpan));

            foreach (DataRow fila in tabla.Rows)
            {
                if (soloPendientes && "" + fila["estado"] != "Pendiente de revisar")
                    continue;

                DateTime fecha;
                TimeSpan entrada;
                TimeSpan salida;

                if (revisarFila("" + fila["identidad"], ((DateTime)fila["fecha"]).ToString("dd/MM/yyyy"), "" + fila["entrada"],
                                "" + fila["salida"], out fecha, out entrada, out salida) != "")
                    continue;

                lista.Rows.Add(fila["fila"], fila["identidad"], fecha, entrada, salida);
            }

            return lista;
        }

        public void revisarEnBaseDatos(DataTable tabla)
        {
            DataTable lista = armarLista(tabla, true);

            if (lista.Rows.Count > 0)
            {
                SqlCommand comando = procedimiento("sp_ValidarImportacionAsistencia");
                agregarLista(comando, "@filas", "dbo.tipo_asistencia_importar", lista);
                DataTable respuesta = consultar(comando);

                foreach (DataRow resultado in respuesta.Rows)
                {
                    foreach (DataRow fila in tabla.Rows)
                    {
                        if ((int)fila["fila"] != (int)resultado["fila"])
                            continue;

                        fila["empleado"] = resultado["empleado"];
                        if ("" + resultado["problema"] == "")
                            fila["estado"] = "Lista para importar";
                        else
                            fila["estado"] = resultado["problema"];
                    }
                }
            }

            foreach (DataRow fila in tabla.Rows)
            {
                fila["valida"] = "" + fila["estado"] == "Lista para importar";
            }
        }

        public int contarProblemas(DataTable tabla)
        {
            int problemas = 0;

            foreach (DataRow fila in tabla.Rows)
            {
                if (!(bool)fila["valida"])
                    problemas++;
            }

            return problemas;
        }

        public bool importar(DataTable tabla, out string mensaje)
        {
            if (tabla.Rows.Count == 0)
            {
                mensaje = "Primero elija un archivo CSV.";
                return false;
            }
            if (contarProblemas(tabla) > 0)
            {
                mensaje = "Corrija el archivo: hay filas con problemas.";
                return false;
            }

            SqlCommand comando = procedimiento("sp_ImportarAsistencia");
            agregarLista(comando, "@filas", "dbo.tipo_asistencia_importar", armarLista(tabla, false));
            return ejecutar(comando, out mensaje);
        }
    }
}
