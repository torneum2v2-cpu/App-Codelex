using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;

namespace Codelex.AccesoDatos
{
    /// <summary>
    /// Importación de asistencia desde un archivo CSV: lee el archivo, revisa cada fila (formato, fechas, horas, identidad,
    /// empleado y duplicados) y guarda todo o nada.
    /// </summary>
    class AsistenciaBD : BaseDatos
    {
        public const int MAXIMO_FILAS = 5000;
        public const int MAXIMO_MESES_ATRAS = 24;
        private const long MAXIMO_BYTES = 2 * 1024 * 1024;
        private const int MINUTOS_MINIMOS = 15;
        private const int HORAS_MAXIMAS = 16;
        private static readonly string[] FORMATOS_FECHA = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };
        private static readonly string[] FORMATOS_HORA = { "hh\\:mm", "h\\:mm", "hh\\:mm\\:ss" };

        /// <summary>
        /// Texto de un archivo CSV de ejemplo con el formato que acepta la importación.
        /// </summary>
        /// <returns>Contenido del CSV de ejemplo (encabezado y cuatro filas).</returns>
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

        /// <summary>
        /// Crea la tabla donde se muestran las filas del archivo antes de importarlas.
        /// </summary>
        /// <returns>Tabla vacía con las columnas de la vista previa.</returns>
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

        /// <summary>
        /// Lee un archivo CSV y llena la vista previa; cada fila queda con su estado (válida o con el problema que tiene).
        /// </summary>
        /// <param name="ruta">Ruta del archivo CSV.</param>
        /// <param name="tabla">Tabla de la vista previa (se vacía y se vuelve a llenar).</param>
        /// <returns>Texto del problema si el archivo no sirve, o texto vacío si se pudo leer.</returns>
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

        /// <summary>
        /// Decide qué carácter separa las columnas (punto y coma, coma o tabulador).
        /// </summary>
        /// <param name="encabezado">Primera línea del archivo.</param>
        /// <returns>Carácter separador.</returns>
        private char detectarSeparador(string encabezado)
        {
            if (encabezado.Contains(';'))
                return ';';
            if (encabezado.Contains('\t'))
                return '\t';

            return ',';
        }

        /// <summary>
        /// Revisa que la primera línea tenga las columnas identidad, fecha, entrada y salida, en ese orden.
        /// </summary>
        /// <param name="encabezado">Primera línea del archivo.</param>
        /// <param name="separador">Carácter que separa las columnas.</param>
        /// <returns>Texto del problema, o texto vacío si el encabezado es correcto.</returns>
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

        /// <summary>
        /// Quita espacios y comillas de una celda.
        /// </summary>
        /// <param name="texto">Texto de la celda.</param>
        /// <returns>Texto limpio.</returns>
        private string limpiarCelda(string texto)
        {
            return texto.Trim().Trim('"').Trim();
        }

        /// <summary>
        /// Agrega una fila del archivo a la vista previa con su estado.
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa.</param>
        /// <param name="numero">Número de línea dentro del archivo (el encabezado es la 1).</param>
        /// <param name="celdas">Valores de la fila.</param>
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

            // Excel quita el cero de la izquierda de las identidades que empiezan con 0 (departamentos 01 a 09)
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

        /// <summary>
        /// Revisa los datos de una fila: identidad hondureña, fecha y horas con sentido.
        /// </summary>
        /// <param name="identidad">Identidad sin guiones.</param>
        /// <param name="fechaTexto">Fecha como viene en el archivo.</param>
        /// <param name="entradaTexto">Hora de entrada como viene en el archivo.</param>
        /// <param name="salidaTexto">Hora de salida como viene en el archivo.</param>
        /// <param name="fecha">(salida) Fecha ya convertida.</param>
        /// <param name="entrada">(salida) Hora de entrada ya convertida.</param>
        /// <param name="salida">(salida) Hora de salida ya convertida.</param>
        /// <returns>Texto del problema, o texto vacío si la fila es válida.</returns>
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

        /// <summary>
        /// Marca las filas donde la misma persona aparece dos veces el mismo día.
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa.</param>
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

        /// <summary>
        /// Arma la tabla que se manda al procedimiento almacenado con las filas que no tienen problemas.
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa.</param>
        /// <param name="soloPendientes">true para mandar solo las filas sin problemas locales.</param>
        /// <returns>Tabla con el formato del tipo tipo_asistencia_importar.</returns>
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

        /// <summary>
        /// Revisa en la base de datos las filas que pasaron las revisiones locales (empleado existe y está activo,
        /// no hay asistencia ese día) y completa el nombre del empleado y el estado de cada fila.
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa.</param>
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

        /// <summary>
        /// Cuenta las filas que no se pueden importar.
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa.</param>
        /// <returns>Cantidad de filas con problemas.</returns>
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

        /// <summary>
        /// Guarda en la base de datos todas las filas del archivo (todo o nada).
        /// </summary>
        /// <param name="tabla">Tabla de la vista previa, sin filas con problemas.</param>
        /// <param name="mensaje">(salida) Mensaje con el resultado.</param>
        /// <returns>true si se importó; false en caso contrario.</returns>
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
