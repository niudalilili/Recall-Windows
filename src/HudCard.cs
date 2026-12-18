// Adapted from Recall/Overlay/CommandHUD.swift.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Recall.UI;

namespace Recall
{
    internal sealed class HudCard : StackPanel
    {
        readonly Profile profile;
        readonly Session session;
        readonly StackPanel rows = new StackPanel();
        readonly TextBlock message;
        public const int CardWidth = 282;
        public const int MarginSize = 32;
        static readonly BitmapSource noise = Texture();

        static BitmapSource Texture()
        {
            var bytes = new byte[192 * 192];
            uint seed = 0x52434C4C;
            for (int i = 0; i < bytes.Length; i++)
            {
                seed = unchecked(seed * 1664525 + 1013904223);
                bytes[i] = (byte)(20 + (seed >> 24) * 7 / 256);
            }
            var tile = BitmapSource.Create(192, 192, 192, 192, PixelFormats.Gray8, null, bytes, 192);
            tile.Freeze();
            return tile;
        }

        static DropShadowEffect Glow(double blur, double strength) => new DropShadowEffect {
            BlurRadius = blur, Color = Colors.White, ShadowDepth = 0, Opacity = strength };

        static Grid Plate(UIElement content, int transparency)
        {
            var tile = new ImageBrush(noise) {
                ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 96, 96),
                TileMode = TileMode.Tile, Opacity = 1.0 - transparency / 100.0 };
            var panel = new Grid();
            panel.At(new Border { CornerRadius = new CornerRadius(12), Background = tile,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 15, ShadowDepth = 3, Direction = 270, Opacity = .2 } });
            panel.At(content);
            return panel;
        }

        static Grid Heading(int transparency)
        {
            var mark = new Path { Width = 20, Height = 20, Fill = B("#FFDC62"),
                Stretch = Stretch.Uniform, Data = Geometry.Parse("M0,5 L10,0 20,5 20,10 10,5 0,10 Z M0,15 L10,10 20,15 20,20 10,15 0,20 Z") };
            var brand = Text("RECALL", 18.5, "#FBFDFF", true);
            brand.FontFamily = new FontFamily("Arial");
            brand.FontWeight = FontWeights.Bold;
            var cn = Text("战备就绪", 16.5, "#FBFDFF", true);
            cn.FontFamily = Chinese;
            var row = Row(mark, brand.Space(12), cn.Space(11));
            row.Height = 44;
            var plate = Plate(row.Space(16, 0, 16), transparency);
            plate.HorizontalAlignment = HorizontalAlignment.Right;
            return plate;
        }

        public static Grid Footer(string text, int transparency, out TextBlock message)
        {
            var row = Columns(32, 45, 0);
            row.Height = 38;
            var esc = Text("esc", 12, "#FBFDFF", true);
            esc.HorizontalAlignment = HorizontalAlignment.Center;
            row.At(new Border { Height = 19, CornerRadius = new CornerRadius(5),
                Background = B("#27FFFFFF"), Child = esc });
            row.At(Text("退出", 12.5, "#FBFDFF").Space(7), 1);
            message = row.At(Text(text, 12.5, "#E6FBFDFF").Space(2), 2);
            message.TextAlignment = TextAlignment.Right;
            var plate = Plate(row.Space(15, 0, 16), transparency);
            plate.Width = CardWidth;
            plate.Height = 38;
            plate.VerticalAlignment = VerticalAlignment.Center;
            return plate;
        }

        public HudCard(Profile p, Session s)
        {
            profile = p; session = s;
            Width = CardWidth;
            VerticalAlignment = VerticalAlignment.Top;
            Effect = p.Transparency > 70
                ? new DropShadowEffect { Color = Colors.Black, ShadowDepth = 1, BlurRadius = 3, Opacity = (p.Transparency - 70) * .02 } : null;
            Children.Add(Heading(p.Transparency));
            Children.Add(Plate(rows.Space(0, 6, 0, 6), p.Transparency).Space(0, 9, 0, 9));
            Children.Add(Footer(p.Footer, p.Transparency, out message));
            Refresh();
        }

        public void Warn(string warning)
        {
            message.Foreground = B("#FFB38D");
            message.Text = warning;
        }

        public void Refresh()
        {
            message.Text = profile.Footer;
            message.Foreground = B("#E6FBFDFF");
            rows.Children.Clear();
            if (session.Count == 0)
            {
                var prompt = Text("请先在设置中启用指令", 14, "#FBFDFF");
                prompt.HorizontalAlignment = HorizontalAlignment.Center;
                rows.Children.Add(new Grid { Height = 64, Children = { prompt } });
            }
            foreach (var slot in session.Slots()) rows.Children.Add(Item(slot));
        }

        Grid Item(Session.Slot slot)
        {
            var row = Columns(48, 0);
            row.Height = 64;
            var command = slot.Item;
            var icon = Picture(Icons.Get(command), 44);
            icon.Opacity = slot.Active ? 1 : .27;
            row.At(icon);
            int count = session.Input.Length;
            var name = Text(command.Name, 16.5, slot.Active ? "#FBFDFF" : "#8CC2C2C2", true);
            name.FontFamily = new FontFamily("Arial, Microsoft YaHei UI");
            name.FontWeight = FontWeights.Bold;
            name.Height = 22;
            if (slot.Active) name.Effect = Glow(count > 0 ? 8 : 5, session.Hit != null ? .58 : count > 0 ? .37 : .17);
            var arrows = Row();
            for (int i = 0; i < command.Keys.Length; ++i)
            {
                bool lit = slot.Active && (count == 0 || i < count);
                var arrow = Arrow(command.Keys[i], 19, B(lit ? "#FBFDFF" : slot.Active ? "#BADADADA" : "#8CC2C2C2"));
                if (lit) arrow.Effect = Glow(count > 0 ? 10 : 4.5, count > 0 ? .72 : .3);
                arrows.Children.Add(arrow.Space(i == 0 ? 0 : 6.5));
            }
            var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            details.Children.Add(name);
            details.Children.Add(arrows.Space(0, 3));
            row.At(details.Space(9.5), 1);
            return row.Space(11.5, 0, 14);
        }
    }
}
