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
    public class VentanaCodelex : Window
    {
        protected string tituloMensajes = "Codelex";

        public VentanaCodelex()
        {
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/sistema-Comunes/codelex.ico"));

            temporizadorBusqueda.Interval = TimeSpan.FromMilliseconds(300);
            temporizadorBusqueda.Tick += temporizadorBusquedaTic;

            Loaded += prepararRedimension;
        }


        private const double ANCHO_MINIMO_PANTALLA = 960;
        private const double ALTO_MINIMO_PANTALLA = 620;
        private const double ANCHO_MINIMO_VENTANA_GRANDE = 700;
        private const double TOLERANCIA_DISENO = 40;

        private Button? botonMaximizar = null;
        private Path? iconoMaximizar = null;
        private Grid? raizVentana = null;
        private ScrollViewer? visorVentana = null;
        private bool maximizada = false;
        private Rect limitesNormales = Rect.Empty;
        private Thickness margenNormal = new Thickness(0);
        private readonly Dictionary<Border, CornerRadius> esquinasNormales = new Dictionary<Border, CornerRadius>();

        private void prepararRedimension(object sender, RoutedEventArgs e)
        {
            Loaded -= prepararRedimension;

            prepararFormularioChico();

            if (SizeToContent != SizeToContent.Manual || WindowStyle != WindowStyle.None
                || double.IsNaN(Width) || Width < ANCHO_MINIMO_VENTANA_GRANDE)
                return;

            double anchoDiseno = Width;
            double altoDiseno = Height;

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

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(8),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            agregarBotonMaximizar();
            agregarDesplazamiento(anchoDiseno, altoDiseno);
        }

        private void prepararFormularioChico()
        {
            if (SizeToContent == SizeToContent.Manual || WindowStyle != WindowStyle.None
                || Content is not Grid raiz || Width < 300)
                return;

            Rect area = areaDeTrabajo();
            MaxHeight = area.Height;

            ScrollViewer visor = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            Content = null;
            visor.Content = raiz;
            Content = visor;

            if (ActualHeight > area.Height)
                Top = area.Top;
        }

        private void agregarDesplazamiento(double anchoDiseno, double altoDiseno)
        {
            if (Content is not Grid raiz)
                return;

            ScrollViewer visor = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            Content = null;
            visor.Content = raiz;
            Content = visor;

            Thickness margen = raiz.Margin;
            double minimoAncho = Math.Min(anchoDiseno, Math.Max(ANCHO_MINIMO_PANTALLA, anchoDiseno - 6 * TOLERANCIA_DISENO));
            raiz.MinWidth = Math.Max(0, minimoAncho - margen.Left - margen.Right - TOLERANCIA_DISENO / 2);
            raiz.MinHeight = Math.Max(0, altoDiseno - margen.Top - margen.Bottom - TOLERANCIA_DISENO);
            raizVentana = raiz;
            visorVentana = visor;
            ajustarTamanoRaiz();
        }

        private void ajustarTamanoRaiz()
        {
            if (raizVentana == null || visorVentana == null)
                return;

            Thickness margen = raizVentana.Margin;
            raizVentana.SetBinding(WidthProperty, new System.Windows.Data.Binding("ViewportWidth")
            {
                Source = visorVentana,
                Converter = new RestaConverter(),
                ConverterParameter = margen.Left + margen.Right
            });
            raizVentana.SetBinding(HeightProperty, new System.Windows.Data.Binding("ViewportHeight")
            {
                Source = visorVentana,
                Converter = new RestaConverter(),
                ConverterParameter = margen.Top + margen.Bottom
            });
        }

        private class RestaConverter : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            {
                return Math.Max(0, (double)value - (double)parameter);
            }

            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            {
                throw new NotSupportedException();
            }
        }

        private void agregarBotonMaximizar()
        {
            Button? minimizar = buscarBotonPorAyuda(this, "Minimizar");
            bool despuesDeMinimizar = minimizar != null;
            minimizar ??= buscarBotonPorAyuda(this, "Cerrar");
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

            panel.Children.Insert(panel.Children.IndexOf(minimizar) + (despuesDeMinimizar ? 1 : 0), botonMaximizar);
        }

        private static Button? buscarBotonPorAyuda(DependencyObject padre, string ayuda)
        {
            int hijos = VisualTreeHelper.GetChildrenCount(padre);

            for (int i = 0; i < hijos; i++)
            {
                DependencyObject hijo = VisualTreeHelper.GetChild(padre, i);

                if (hijo is Button boton && "" + boton.ToolTip == ayuda)
                    return boton;

                Button? encontrado = buscarBotonPorAyuda(hijo, ayuda);
                if (encontrado != null)
                    return encontrado;
            }

            return null;
        }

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

        private void aplicarMarcoMaximizado()
        {
            Grid? raiz = raizVentana ?? Content as Grid;
            if (raiz != null)
            {
                if (maximizada)
                {
                    margenNormal = raiz.Margin;
                    raiz.Margin = new Thickness(0);
                    ajustarTamanoRaiz();
                    esquinasNormales.Clear();
                    cuadrarEsquinas(raiz, 0);
                }
                else
                {
                    raiz.Margin = margenNormal;
                    ajustarTamanoRaiz();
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

        protected void buscarConRetraso(Action accion)
        {
            accionPendiente = accion;
            temporizadorBusqueda.Stop();
            temporizadorBusqueda.Start();
        }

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

        protected void minimizarClic(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        protected virtual void salirClic(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected void cerrarClic(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected void aviso(string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, false);
        }

        protected void mostrarMensaje(bool correcto, string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, correcto);
        }

        protected bool faltaSeleccion(bool falta, string que)
        {
            if (falta)
                mostrarAviso("Seleccione " + que + " de la tabla.");

            return falta;
        }

        protected void mostrarAviso(string mensaje)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, mensaje, false);
        }

        protected bool preguntar(string pregunta)
        {
            return MensajeCodelex.preguntar(this, tituloMensajes, pregunta);
        }

        protected void mostrarError(Exception ex)
        {
            MensajeCodelex.mostrar(this, tituloMensajes, ex.Message, false);
        }

        protected void soloNumeros(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Validacion.soloNumeros(e.Text);
        }

        protected void soloDecimales(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Validacion.soloDecimales(e.Text);
        }

        protected int idSeleccionado(ComboBox combo)
        {
            ItemLista? item = combo.SelectedItem as ItemLista;
            if (item == null)
                return 0;

            return item.id;
        }

        public static Brush pincel(string color)
        {
            SolidColorBrush pincel = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            pincel.Freeze();
            return pincel;
        }

        protected static string vacio(string texto)
        {
            if (texto.Trim() == "")
                return "—";

            return texto;
        }
    }
}
