using Codelex.AccesoDatos;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Codelex
{
    /// <summary>
    /// Ventana base de Codelex: reúne lo que repiten todas las pantallas (arrastrar, minimizar,
    /// cerrar, mensajes y teclas permitidas). Cada pantalla hereda de esta clase.
    /// </summary>
    public class VentanaCodelex : Window
    {
        /// <summary>
        /// Título que muestran los mensajes de esta pantalla; cada ventana lo pone al abrirse.
        /// </summary>
        protected string tituloMensajes = "Codelex";

        /// <summary>
        /// Pone el ícono de Codelex en la ventana y en la barra de tareas.
        /// </summary>
        public VentanaCodelex()
        {
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/sistema-Comunes/codelex.ico"));

            temporizadorBusqueda.Interval = TimeSpan.FromMilliseconds(300);
            temporizadorBusqueda.Tick += temporizadorBusquedaTic;

            Loaded += prepararRedimension;
        }

        // ---------- Tamaño de la ventana (maximizar y cambiar de tamaño) ----------

        private const double ANCHO_MINIMO_PANTALLA = 960;
        private const double ALTO_MINIMO_PANTALLA = 620;
        private const double ANCHO_MINIMO_VENTANA_GRANDE = 700;

        private Button? botonMaximizar = null;
        private Path? iconoMaximizar = null;
        private bool maximizada = false;
        private Rect limitesNormales = Rect.Empty;
        private Thickness margenNormal = new Thickness(0);
        private readonly Dictionary<Border, CornerRadius> esquinasNormales = new Dictionary<Border, CornerRadius>();

        /// <summary>
        /// Las pantallas grandes (no los mensajes ni los formularios chicos) se pueden agrandar, achicar y maximizar.
        /// El contenido se acomoda solo porque las columnas y filas usan tamaños proporcionales.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void prepararRedimension(object sender, RoutedEventArgs e)
        {
            Loaded -= prepararRedimension;

            if (SizeToContent != SizeToContent.Manual || WindowStyle != WindowStyle.None
                || double.IsNaN(Width) || Width < ANCHO_MINIMO_VENTANA_GRANDE)
                return;

            // Si la pantalla es más chica que la ventana (por ejemplo una laptop de 1366 x 768), se ajusta al área disponible.
            Rect area = areaDeTrabajo();
            double ancho = Math.Min(Width, area.Width);
            double alto = Math.Min(Height, area.Height);
            if (ancho != Width || alto != Height)
            {
                Width = ancho;
                Height = alto;
                Left = area.Left + (area.Width - ancho) / 2;
                Top = area.Top + (area.Height - alto) / 2;
            }

            ResizeMode = ResizeMode.CanResize;
            MinWidth = Math.Min(ancho, ANCHO_MINIMO_PANTALLA);
            MinHeight = Math.Min(alto, ALTO_MINIMO_PANTALLA);

            // Bordes para cambiar el tamaño con el mouse, sin barra de título de Windows.
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(8),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            agregarBotonMaximizar();
        }

        /// <summary>
        /// Agrega el botón de maximizar junto al de minimizar de la barra superior.
        /// </summary>
        private void agregarBotonMaximizar()
        {
            Button? minimizar = buscarBotonMinimizar(this);
            if (minimizar == null || minimizar.Parent is not Panel panel)
                return;

            iconoMaximizar = new Path
            {
                Data = Geometry.Parse("M0,0 H10 V10 H0 Z"),
                StrokeThickness = 1.4
            };
            iconoMaximizar.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });

            botonMaximizar = new Button { Content = iconoMaximizar, ToolTip = "Maximizar" };
            if (minimizar.Style != null)
                botonMaximizar.Style = minimizar.Style;
            botonMaximizar.Click += (s, a) => alternarMaximizado();

            panel.Children.Insert(panel.Children.IndexOf(minimizar) + 1, botonMaximizar);
        }

        /// <summary>
        /// Busca en la ventana el botón con la ayuda "Minimizar".
        /// </summary>
        /// <param name="padre">Elemento donde se busca.</param>
        /// <returns>El botón, o null si la ventana no lo tiene.</returns>
        private static Button? buscarBotonMinimizar(DependencyObject padre)
        {
            int hijos = VisualTreeHelper.GetChildrenCount(padre);

            for (int i = 0; i < hijos; i++)
            {
                DependencyObject hijo = VisualTreeHelper.GetChild(padre, i);

                if (hijo is Button boton && "" + boton.ToolTip == "Minimizar")
                    return boton;

                Button? encontrado = buscarBotonMinimizar(hijo);
                if (encontrado != null)
                    return encontrado;
            }

            return null;
        }

        /// <summary>
        /// Maximiza la ventana (ocupa toda el área de trabajo del monitor, sin tapar la barra de tareas)
        /// o la devuelve a su tamaño normal.
        /// </summary>
        protected void alternarMaximizado()
        {
            if (ResizeMode == ResizeMode.NoResize)
                return;

            if (maximizada)
            {
                Left = limitesNormales.Left;
                Top = limitesNormales.Top;
                Width = limitesNormales.Width;
                Height = limitesNormales.Height;
            }
            else
            {
                limitesNormales = new Rect(Left, Top, Width, Height);
                Rect area = areaDeTrabajo();
                Left = area.Left;
                Top = area.Top;
                Width = area.Width;
                Height = area.Height;
            }

            maximizada = !maximizada;
            aplicarMarcoMaximizado();
        }

        /// <summary>
        /// Calcula el área de trabajo (el monitor sin la barra de tareas) donde está la ventana, en unidades de WPF.
        /// </summary>
        /// <returns>Rectángulo del área de trabajo.</returns>
        private Rect areaDeTrabajo()
        {
            Rect area = SystemParameters.WorkArea;

            IntPtr ventana = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (ventana == IntPtr.Zero)
                return area;

            MONITORINFO info = new MONITORINFO { tamano = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(MonitorFromWindow(ventana, 2), ref info))
                return area;

            PresentationSource? fuente = PresentationSource.FromVisual(this);
            if (fuente?.CompositionTarget == null)
                return area;

            Matrix aUnidades = fuente.CompositionTarget.TransformFromDevice;
            Point arriba = aUnidades.Transform(new Point(info.trabajo.izquierda, info.trabajo.arriba));
            Point abajo = aUnidades.Transform(new Point(info.trabajo.derecha, info.trabajo.abajo));

            return new Rect(arriba, abajo);
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT
        {
            public int izquierda;
            public int arriba;
            public int derecha;
            public int abajo;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int tamano;
            public RECT monitor;
            public RECT trabajo;
            public uint banderas;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr ventana, uint banderas);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        /// <summary>
        /// Al maximizar se quitan el margen de la sombra, las esquinas redondeadas y los bordes de arrastre
        /// para que la ventana ocupe toda el área de trabajo; al restaurar se devuelve todo.
        /// </summary>
        private void aplicarMarcoMaximizado()
        {
            if (Content is Grid raiz)
            {
                if (maximizada)
                {
                    margenNormal = raiz.Margin;
                    raiz.Margin = new Thickness(0);
                    esquinasNormales.Clear();
                    cuadrarEsquinas(raiz, 0);
                }
                else
                {
                    raiz.Margin = margenNormal;
                    foreach (KeyValuePair<Border, CornerRadius> esquina in esquinasNormales)
                        esquina.Key.CornerRadius = esquina.Value;
                    esquinasNormales.Clear();
                }
            }

            WindowChrome? marco = WindowChrome.GetWindowChrome(this);
            if (marco != null)
                marco.ResizeBorderThickness = maximizada ? new Thickness(0) : new Thickness(8);

            if (botonMaximizar != null && iconoMaximizar != null)
            {
                botonMaximizar.ToolTip = maximizada ? "Restaurar" : "Maximizar";
                iconoMaximizar.Data = Geometry.Parse(maximizada ? "M2,0 H10 V8 M0,2 H8 V10 H0 Z" : "M0,0 H10 V10 H0 Z");
            }
        }

        /// <summary>
        /// Quita las esquinas redondeadas del marco de la ventana (solo los primeros niveles, no las tarjetas).
        /// </summary>
        /// <param name="padre">Elemento donde se busca.</param>
        /// <param name="nivel">Profundidad actual.</param>
        private void cuadrarEsquinas(DependencyObject padre, int nivel)
        {
            if (nivel > 2)
                return;

            foreach (object hijo in LogicalTreeHelper.GetChildren(padre))
            {
                if (hijo is not DependencyObject elemento)
                    continue;

                if (elemento is Border borde && (borde.CornerRadius.TopLeft >= 12 || borde.CornerRadius.BottomLeft >= 12))
                {
                    esquinasNormales[borde] = borde.CornerRadius;
                    borde.CornerRadius = new CornerRadius(0);
                }

                cuadrarEsquinas(elemento, nivel + 1);
            }
        }

        private readonly DispatcherTimer temporizadorBusqueda = new DispatcherTimer();
        private Action? accionPendiente = null;

        /// <summary>
        /// Ejecuta una acción (por ejemplo buscar) cuando el usuario deja de escribir por un momento,
        /// para no consultar la base de datos con cada letra.
        /// </summary>
        /// <param name="accion">Método que se ejecuta cuando pasa la pausa.</param>
        protected void buscarConRetraso(Action accion)
        {
            accionPendiente = accion;
            temporizadorBusqueda.Stop();
            temporizadorBusqueda.Start();
        }

        /// <summary>
        /// Pasó la pausa de escritura: ejecuta la acción pendiente y muestra el error si falla.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        private void temporizadorBusquedaTic(object? sender, EventArgs e)
        {
            temporizadorBusqueda.Stop();

            try
            {
                if (accionPendiente != null)
                    accionPendiente();
            }
            catch (Exception ex)
            {
                mostrarError(ex);
            }
        }

        /// <summary>
        /// Permite mover la ventana arrastrando la barra superior con el mouse.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void arrastrarVentana(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2 && ResizeMode != ResizeMode.NoResize)
            {
                alternarMaximizado();
                return;
            }

            if (e.ButtonState == MouseButtonState.Pressed && !maximizada)
                DragMove();
        }

        /// <summary>
        /// Minimiza la ventana.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void minimizarClic(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        /// <summary>
        /// Cierra la ventana (las pantallas que necesitan otra cosa al salir lo reemplazan).
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected virtual void salirClic(object sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// Cierra la ventana.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void cerrarClic(object sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// Muestra un mensaje de aviso (error) al usuario.
        /// </summary>
        /// <param name="mensaje">Mensaje con el resultado.</param>
        protected void aviso(string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, false);
        }

        /// <summary>
        /// Muestra un mensaje de éxito o de error según el resultado.
        /// </summary>
        /// <param name="correcto">true si es un mensaje de éxito; false si es un error.</param>
        /// <param name="mensaje">Mensaje con el resultado.</param>
        protected void mostrarMensaje(bool correcto, string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, correcto);
        }

        /// <summary>
        /// Avisa "Seleccione ... de la tabla" cuando falta elegir una fila. Es la única copia de ese aviso.
        /// </summary>
        /// <param name="falta">true si no hay nada seleccionado.</param>
        /// <param name="que">Qué hay que elegir, por ejemplo "un cliente".</param>
        /// <returns>true si falta la selección (y ya se mostró el aviso); false si hay algo seleccionado.</returns>
        protected bool faltaSeleccion(bool falta, string que)
        {
            if (falta)
                mostrarAviso("Seleccione " + que + " de la tabla.");

            return falta;
        }

        /// <summary>
        /// Muestra un aviso de que algo no se pudo hacer (con el título de esta pantalla).
        /// </summary>
        /// <param name="mensaje">Texto del aviso.</param>
        protected void mostrarAviso(string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, false);
        }

        /// <summary>
        /// Hace una pregunta de sí o no al usuario (con el título de esta pantalla).
        /// </summary>
        /// <param name="pregunta">Texto de la pregunta.</param>
        /// <returns>true si el usuario contestó que sí; false en caso contrario.</returns>
        protected bool preguntar(string pregunta)
        {
            return MensajeCodelex.preguntar(this, tituloMensajes, pregunta);
        }

        /// <summary>
        /// Muestra un mensaje con el error ocurrido.
        /// </summary>
        /// <param name="ex">Excepción que se produjo.</param>
        protected void mostrarError(Exception ex)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, ex.Message, false);
        }

        /// <summary>
        /// Deja escribir solo dígitos en una caja de texto.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void soloNumeros(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Validacion.soloNumeros(e.Text);
        }

        /// <summary>
        /// Deja escribir solo dígitos y separador decimal en una caja de texto.
        /// </summary>
        /// <param name="sender">Control que originó el evento.</param>
        /// <param name="e">Datos del evento.</param>
        protected void soloDecimales(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Validacion.soloDecimales(e.Text);
        }

        /// <summary>
        /// Devuelve el identificador del elemento elegido en una lista desplegable.
        /// </summary>
        /// <param name="combo">Lista desplegable.</param>
        /// <returns>Identificador elegido; 0 si no hay nada elegido.</returns>
        protected int idSeleccionado(ComboBox combo)
        {
            ItemLista? item = combo.SelectedItem as ItemLista;
            if (item == null)
                return 0;

            return item.id;
        }

        /// <summary>
        /// Crea un pincel fijo a partir de un color escrito como texto (por ejemplo "#1E88E5").
        /// </summary>
        /// <param name="color">Color en texto.</param>
        /// <returns>Pincel listo para usar.</returns>
        public static Brush pincel(string color)
        {
            SolidColorBrush pincel = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            pincel.Freeze();
            return pincel;
        }

        /// <summary>
        /// Devuelve una raya si el texto está vacío, para no dejar campos en blanco.
        /// </summary>
        /// <param name="texto">Texto a revisar.</param>
        /// <returns>El mismo texto, o "—" si estaba vacío.</returns>
        protected static string vacio(string texto)
        {
            if (texto.Trim() == "")
                return "—";

            return texto;
        }
    }
}
