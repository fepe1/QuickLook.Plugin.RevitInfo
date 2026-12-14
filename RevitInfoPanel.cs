// RevitInfoPanel.cs
// Interfaz de la vista previa, construida en codigo (sin XAML) para que sea facil de leer:
// miniatura a la izquierda y tabla de datos a la derecha.

using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickLook.Plugin.RevitInfo
{
    public class RevitInfoPanel : UserControl
    {
        internal RevitInfoPanel(string path, RevitFileInfo info)
        {
            var file = new FileInfo(path);

            var root = new Grid { Margin = new Thickness(24), UseLayoutRounding = true };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- Columna izquierda: miniatura ----
            FrameworkElement thumb = BuildThumbnail(info.PreviewPng);
            thumb.Margin = new Thickness(0, 0, 24, 0);
            thumb.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(thumb, 0);
            root.Children.Add(thumb);

            // ---- Columna derecha: datos ----
            var right = new StackPanel();
            Grid.SetColumn(right, 1);
            root.Children.Add(right);

            right.Children.Add(new TextBlock
            {
                Text = info.Version != null ? "Revit " + info.Version : "Versión no detectada",
                FontSize = 30,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 2)
            });
            right.Children.Add(new TextBlock
            {
                Text = file.Name,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            });

            var table = new Grid();
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            right.Children.Add(table);

            AddRow(table, "Build", info.Build);
            AddRow(table, "Worksharing", info.Worksharing);
            AddRow(table, "Archivo central", info.CentralPath);
            AddRow(table, "Último guardado en", info.LastSavePath);
            AddRow(table, "Usuario", info.Username);
            AddRow(table, "Tamaño", FormatSize(file.Length));
            AddRow(table, "Modificado", file.LastWriteTime.ToString("dd/MM/yyyy  h:mm tt", CultureInfo.CurrentCulture));
            AddRow(table, "Carpeta", file.DirectoryName);

            if (info.Error != null)
            {
                right.Children.Add(new TextBlock
                {
                    Text = info.Error,
                    Foreground = Brushes.IndianRed,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 12, 0, 0)
                });
            }

            Content = new ScrollViewer
            {
                Content = root,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
        }

        private static FrameworkElement BuildThumbnail(byte[] png)
        {
            if (png != null)
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = new MemoryStream(png);
                    bmp.EndInit();
                    bmp.Freeze();

                    // Tamano nativo: cada pixel de la miniatura = un pixel de pantalla.
                    // Antes se ampliaba hasta 256 px y por eso se veia borrosa.
                    var img = new Image
                    {
                        Source = bmp,
                        Stretch = Stretch.Uniform,
                        StretchDirection = StretchDirection.DownOnly, // solo reduce, nunca amplia
                        UseLayoutRounding = true,                     // evita medios pixeles
                        SnapsToDevicePixels = true
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                    // Tamano inicial suponiendo pantalla al 100 %
                    SetNativeSize(img, bmp, 1.0, 1.0);

                    // Al mostrarse, se corrige segun la escala real de Windows (125 %, 150 %...)
                    img.Loaded += (s, e) =>
                    {
                        DpiScale dpi = VisualTreeHelper.GetDpi(img);
                        SetNativeSize(img, bmp, dpi.DpiScaleX, dpi.DpiScaleY);
                    };
                    return img;
                }
                catch (Exception)
                {
                    // Si la miniatura esta danada se muestra el icono generico
                }
            }

            // Sin miniatura: recuadro azul con "R", al estilo del icono de Revit
            return new Border
            {
                Width = 160,
                Height = 160,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(0x18, 0x6B, 0xC9)),
                Child = new TextBlock
                {
                    Text = "R",
                    FontSize = 84,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        // Ignora los DPI guardados dentro del PNG (a veces 72) y usa los pixeles reales
        private static void SetNativeSize(Image img, BitmapSource bmp, double scaleX, double scaleY)
        {
            const double max = 256;
            double w = bmp.PixelWidth / scaleX;
            double h = bmp.PixelHeight / scaleY;
            double k = Math.Min(1.0, Math.Min(max / w, max / h)); // si es mas grande que 256, se reduce
            img.Width = w * k;
            img.Height = h * k;
        }

        private static void AddRow(Grid table, string label, string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var l = new TextBlock { Text = label, Margin = new Thickness(0, 3, 16, 3) };
            // Color secundario del tema de QuickLook (se adapta a modo claro/oscuro)
            l.SetResourceReference(TextBlock.ForegroundProperty, "WindowTextForegroundAlternative");
            Grid.SetRow(l, row);
            Grid.SetColumn(l, 0);
            table.Children.Add(l);

            var v = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
            Grid.SetRow(v, row);
            Grid.SetColumn(v, 1);
            table.Children.Add(v);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            return (bytes / 1024.0).ToString("0") + " KB";
        }
    }
}
