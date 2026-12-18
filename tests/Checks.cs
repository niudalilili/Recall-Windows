using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Recall
{
    internal static class Checks
    {
        static int passed;
        internal static void Assert(bool condition, string label)
        {
            if (!condition) throw new Exception("FAIL " + label);
            Console.WriteLine($"OK {++passed}: {label}");
        }

        internal static void Render(FrameworkElement view, int width, int height, string name)
        {
            var root = new Grid { Background = new LinearGradientBrush(Color.FromRgb(42, 56, 82),
                Color.FromRgb(111, 117, 139), 46), Width = width, Height = height, Children = { view } };
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            var b = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            b.Render(root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(b));
            using (var file = File.Create("artifacts/" + name + ".png")) enc.Save(file);
            root.Children.Clear();
        }

        static void RenderWindow(Window w, string name)
        {
            var content = (FrameworkElement)w.Content;
            w.Content = null;
            var frame = new Border { Background = w.Background, Child = content, UseLayoutRounding = true };
            TextBlock.SetFontFamily(frame, w.FontFamily);
            TextBlock.SetFontSize(frame, w.FontSize);
            TextBlock.SetForeground(frame, w.Foreground);
            TextOptions.SetTextFormattingMode(frame, TextFormattingMode.Display);
            Render(frame, (int)w.Width - 16, (int)w.Height - 39, name);
            frame.Child = null;
            w.Content = content;
        }

        static IEnumerable<T> Descendants<T>(DependencyObject obj) where T : DependencyObject
        {
            if (obj is T t) yield return t;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); ++i)
                foreach (var child in Descendants<T>(VisualTreeHelper.GetChild(obj, i))) yield return child;
        }

        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        static void Logic(Profile p)
        {
            var all = p.Commands;
            Assert(all.Count == 6 && all.All(c => Icons.Get(c) != Icons.Brand), "6 installed applications with native icons");
            Assert(new Command { Keys = "" }.Issue(all) != null, "empty sequence rejected");
            Assert(new Command { Keys = "↑↑↑↑↑↑↑↑↑" }.Issue(all) != null, "length limit");
            Assert(new Command { Keys = "↓↓↓↓↓↓↓↓" }.Issue(all) == null, "8-key sequence allowed");
            Assert(new Command { Keys = "↑↓" }.Issue(all) != null, "shorter prefix rejected");
            Assert(new Command { Keys = "↑↓→←" }.Issue(all) != null, "longer prefix rejected");
            Assert(new Command { Keys = "↑↓→" }.Issue(all) != null, "duplicate rejected");
            Assert(all[0].Copy().Issue(all) == null, "edit own sequence");
            var q = p.Copy();
            q.Commands[0].Enabled = false;
            Assert(new Command { Keys = "↑↓→" }.Issue(q.Commands) != null, "disabled sequence reserved");
            var s = new Session(q, 780);
            Assert(s.Press("↑") && s.Press("↓") && !s.Press("→") && s.Input == "↑↓", "disabled command cannot launch");
            s.Undo();
            Assert(s.Input == "↑", "undo after mismatch");
            s = new Session(p, 800);
            Assert(s.Count == 5 && !s.Slots().Any(x => x.Item.Name == "计算器"), "display limit");
            Assert(s.Press("→") && s.Slots().First().Item.Name == "计算器", "show hidden match");
            s.Undo();
            Assert(s.Slots().Select(x => x.Item).SequenceEqual(all.Take(5)), "undo restores pinned slots");
            s.Press("→"); s.Press("↑"); s.Press("→"); s.Undo();
            Assert(s.Hit?.Name == "计算器" && !s.Press("↑") && s.Input == "→↑→", "one-shot match");
            q = p.Copy();
            q.Commands.Last().LastUsed = 99;
            Assert(new Session(q, 900).Slots().First().Item.Name == "计算器", "recent order");
            q.Recent = false;
            Assert(new Session(q, 900).Slots().First().Item.Name == "终端", "manual order");
            Assert(new Session(q, 305).Count == 2, "short screen");
            Assert(Profile.NormalizeFooter("一二三四五六七八九十甲乙丙") == "一二三四五六七八九十甲乙", "footer maximum");
            Assert(Profile.NormalizeFooter("一\r\n二\t三") == "一 二 三", "single line");
            q.Limit = 100; q.Dim = 120; q.Transparency = -10; q.Validate();
            Assert(q.Limit == 8 && q.Dim == 60 && q.Transparency == 0, "range normalization");
            Assert(Shell.IsTarget(Path.GetFullPath("dist/Recall.exe")) && Shell.IsTarget(@"C:\Demo.lnk")
                && !Shell.IsTarget("https://invalid") && !Shell.IsTarget(@"C:\demo.cmd"), "Windows target types");
            bool missing = false;
            try { Shell.Launch(Path.GetFullPath("artifacts/" + Guid.NewGuid() + ".exe")); }
            catch (FileNotFoundException) { missing = true; }
            Assert(missing, "missing file");
        }

        static void Persistence(Profiles store, Profile p)
        {
            var draft = p.Copy();
            draft.Commands[0].Icon = Icons.Import("assets/Recall.png");
            draft.Commands[1].Icon = Icons.Import("assets/Recall.ico");
            draft.Commands[2].Enabled = false;
            draft.Footer = "状态保留";
            draft.VirtualKey = 120;
            store.Save(draft);
            store.Load();
            var copy = store.Current;
            Assert(copy.Commands[0].Id == draft.Commands[0].Id && copy.Footer == "状态保留" &&
                !copy.Commands[2].Enabled && copy.VirtualKey == 120, "saved settings survive reload");
            Assert(Icons.Get(copy.Commands[0]).PixelWidth == 128 && Icons.Get(copy.Commands[1]).PixelWidth == 192, "PNG and ICO import");
            bool rejected = false;
            try { Icons.Import("artifacts/hud.png"); } catch (InvalidDataException) { rejected = true; }
            Assert(rejected, "non-square icon rejected");
            var bad = copy.Copy();
            bad.Commands[1].Keys = bad.Commands[0].Keys;
            try { store.Save(bad); } catch (InvalidDataException) { }
            store.Load();
            Assert(store.Current.Commands[1].Keys == "↑↓←", "failed write preserves saved list");
            store.Save(new Profile());
            store.Load();
            Assert(store.Current.Commands.Count == 0 && new Session(store.Current, 800).Count == 0, "no reseeding an empty profile");
            store.Save(p);
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                UI.Init(app);
                if (args.Contains("--live")) return Live.Run(app);
                var p = Shell.Examples();
                p.Validate();
                Logic(p);
                Console.WriteLine(string.Join("\n", p.Commands.Select(c => $"{c.Name} {c.Keys} {c.Target} {Icons.Get(c).PixelWidth}px")));
                var s = new Session(p, 900);
                s.Press("↑"); s.Press("↓");
                Render(new HudCard(p, s).Space(0, 24), 340, 490, "hud");
                Assert(s.Press("→") && s.Hit.Name == "终端", "terminal");
                var store = new Profiles("artifacts/test-data");
                Persistence(store, p);
                using (var host = new Host(store))
                {
                    var settings = new Settings(host);
                    RenderWindow(settings, "settings");
                    settings.ShowPage(true);
                    RenderWindow(settings, "general");
                    settings.ShowPage(false);
                    RenderWindow(settings, "settings");
                    var editor = new Editor(host, p.Commands.First());
                    RenderWindow(editor, "editor");
                    var buttons = Descendants<Button>((FrameworkElement)editor.Content).ToList();
                    var save = buttons.Single(b => Equals(b.Content, "保存"));
                    Click(buttons.Single(b => Equals(b.Content, "清空")));
                    Assert(!save.IsEnabled, "editor disables saving empty input");
                    foreach (var ch in "↑↓→") Click(buttons.First(b => System.Windows.Automation.AutomationProperties.GetName(b) == ch.ToString()));
                    Assert(save.IsEnabled, "editor accepts a correct sequence");
                    RenderWindow(new AppPicker(), "picker");
                }
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
