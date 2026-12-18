using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Recall
{
    internal static class UI
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily Chinese = new FontFamily("Microsoft YaHei UI");
        public static readonly FontFamily Symbols = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static void Init(Application app)
        {
            using (var stream = Icons.Resource("Theme.xaml"))
                app.Resources = (ResourceDictionary)XamlReader.Load(stream);
        }

        public static Brush B(string color) => color.StartsWith("#", StringComparison.Ordinal)
            ? (Brush)new BrushConverter().ConvertFromString(color)
            : (Brush)Application.Current.FindResource(color);

        public static TextBlock Text(string value, double size = 14, string color = "Ink", bool bold = false)
            => new TextBlock { Text = value, FontSize = size, Foreground = B(color), FontFamily = Font,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };

        public static TextBlock Glyph(string glyph, double size = 16, string color = "Ink")
        {
            var t = Text(glyph, size, color);
            t.FontFamily = Symbols;
            return t;
        }

        public static StackPanel Row(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var item in items) p.Children.Add(item);
            return p;
        }

        public static T Space<T>(this T element, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
        {
            element.Margin = new Thickness(l, t, r, b);
            return element;
        }

        public static T At<T>(this Grid grid, T element, int col = 0, int row = 0) where T : UIElement
        {
            Grid.SetColumn(element, col);
            Grid.SetRow(element, row);
            grid.Children.Add(element);
            return element;
        }

        public static Grid Columns(params double[] widths)
        {
            var grid = new Grid();
            foreach (var w in widths) grid.ColumnDefinitions.Add(new ColumnDefinition {
                Width = w < 0 ? GridLength.Auto : w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            return grid;
        }

        public static Grid Lines(params double[] heights)
        {
            var grid = new Grid();
            foreach (var h in heights) grid.RowDefinitions.Add(new RowDefinition {
                Height = h < 0 ? GridLength.Auto : h == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(h) });
            return grid;
        }

        public static Button Button(object content, Action action, bool accent = false)
        {
            var b = new Button { Content = content };
            if (accent) { b.Background = B("Accent"); b.Foreground = B("Rail"); b.FontWeight = FontWeights.SemiBold; }
            if (action != null) b.Click += (s, e) => action();
            return b;
        }

        public static Button Small(string glyph, string title, Action action)
        {
            var b = Button(Glyph(glyph, 15, "Muted"), action);
            b.Width = 32; b.Height = 32; b.Padding = new Thickness(0);
            b.Background = Brushes.Transparent; b.ToolTip = title;
            AutomationProperties.SetName(b, title);
            return b;
        }

        public static Image Picture(ImageSource src, double size)
        {
            var image = new Image { Source = src, Width = size, Height = size, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }

        public static Path Arrow(char dir, double size, Brush brush)
        {
            int angle = "↑→↓←".IndexOf(dir) * 90;
            return new Path { Width = size, Height = size, Fill = brush, Stretch = Stretch.Fill,
                Data = Geometry.Parse("M9.5,0 L19,10.05 H14 V18.5 H5 V10.05 H0 Z"),
                RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(angle) };
        }

        public static ScrollViewer Scroll(UIElement body)
        {
            var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
            scroll.Resources[SystemParameters.VerticalScrollBarWidthKey] = 8d;
            return scroll;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static void Setup(Window w, string title, double width, double height)
        {
            w.Title = title; w.Width = width; w.Height = Math.Min(height, SystemParameters.WorkArea.Height);
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            w.Background = B("Page"); w.Foreground = B("Ink"); w.FontFamily = Font;
            w.FontSize = 14; w.Icon = Icons.Brand; w.UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
            w.SourceInitialized += (s, e) =>
            {
                int yes = 1, dark = 0x191614;
                var h = new WindowInteropHelper(w).Handle;
                DwmSetWindowAttribute(h, 20, ref yes, sizeof(int));
                DwmSetWindowAttribute(h, 35, ref dark, sizeof(int));
            };
        }
    }
}
