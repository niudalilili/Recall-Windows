using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Recall.UI;

namespace Recall
{
    internal sealed partial class Settings : Window
    {
        readonly Host host;
        readonly Grid page;
        readonly Button commands, general, summon;
        readonly StackPanel list = new StackPanel();
        readonly TextBlock status = Text("", 13, "Muted");
        readonly ScrollViewer scroller;
        bool onGeneral;

        public Settings(Host model)
        {
            host = model;
            Setup(this, "Recall 设置", 932, 656);
            MinWidth = 848; MinHeight = Math.Min(520, SystemParameters.WorkArea.Height);
            var root = Columns(190, 0);
            Content = root;
            var sidebar = Lines(90, 44, 44, 0, -1, 54);
            sidebar.Background = B("Rail");
            root.At(sidebar);
            var wordmark = Text("Recall", 24, "Ink", true);
            sidebar.At(Row(Picture(Icons.Brand, 42), wordmark.Space(10, -3)).Space(21, 0, 0, 2));
            commands = Nav("\uE8FD", "指令管理", () => ShowPage(false));
            general = Nav("\uE713", "通用设置", () => ShowPage(true));
            sidebar.At(commands, 0, 1);
            sidebar.At(general, 0, 2);
            summon = Button("", host.Toggle);
            summon.Height = 76;
            summon.Padding = new Thickness(0);
            summon.Background = B("Tile");
            summon.HorizontalContentAlignment = HorizontalAlignment.Left;
            sidebar.At(summon.Space(16, 0, 16), 0, 4);
            sidebar.At(Text("Windows   /   v1.0.0", 12, "Muted").Space(25, 0, 0, 5), 0, 5);
            page = root.At(Lines(43, 38, 0, 44).Space(28, 22, 28, 6), 1);
            scroller = Scroll(list);
            PreviewKeyDown += (sender, e) =>
            {
                if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    e.Handled = true; Edit(null);
                }
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            };
            ShowPage(host.Keys.Error != null);
        }

        Button Nav(string symbol, string title, Action click)
        {
            var b = Button(Row(Glyph(symbol, 17), Text(title, 14, "Ink", true).Space(13)), click);
            b.Padding = new Thickness(14, 0, 0, 0);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Height = 40;
            return b.Space(13, 0, 13);
        }

        internal void ShowPage(bool settings)
        {
            onGeneral = settings;
            foreach (var b in new[] { commands, general })
            {
                bool active = (b == general) == settings;
                b.Background = active ? B("#303237") : Brushes.Transparent;
                foreach (TextBlock t in ((StackPanel)b.Content).Children) t.Foreground = B(active ? "Accent" : "Muted");
            }
            var panel = new StackPanel();
            panel.Children.Add(Row(Glyph("\uE765", 14, "Muted"), Text("呼出战备栏", 12, "Muted").Space(7)));
            panel.Children.Add(Text(host.Keys.Error == null ? host.Shortcut : "快捷键不可用", 13,
                host.Keys.Error == null ? "Accent" : "Alert", true).Space(0, 7));
            summon.Content = panel.Space(13, 0, 5);
            page.Children.Clear();
            var top = page.At(Columns(0, -1));
            top.At(Text(settings ? "通用设置" : "指令管理", 23, "Ink", true));
            if (settings) General();
            else
            {
                var add = Button(Row(Glyph("\uE710", 14, "Rail"), Text("新建指令", 13, "Rail", true).Space(7)), () => Edit(null), true);
                add.ToolTip = "Ctrl + N";
                top.At(add, 1);
                page.At(status.Space(1, 0, 0, 8), 0, 1);
                if (scroller.Parent is Grid prior) prior.Children.Remove(scroller);
                var table = Lines(40, 0);
                table.At(TableHeader());
                table.At(scroller, 0, 1);
                page.At(new Border { Background = B("Tile"), BorderBrush = B("Line"),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = table }, 0, 2);
                page.At(Text("拖动左侧手柄调整顺序，点击应用编辑指令。", 12, "Muted"), 0, 3);
                Refresh();
            }
        }

        static Grid TableGrid() => Columns(38, 0, 205, 62, 78);
        static Grid TableHeader()
        {
            var line = TableGrid();
            line.At(Text("应用", 12, "Muted", true), 1);
            line.At(Text("方向指令", 12, "Muted", true), 2);
            line.At(Text("启用", 12, "Muted", true).Space(8), 3);
            line.At(Text("操作", 12, "Muted", true).Space(18), 4);
            return line;
        }

        void Refresh()
        {
            var p = host.P;
            status.Text = $"已启用 {p.Commands.Count(c => c.Enabled)} / {p.Commands.Count}    ·    " +
                (p.Recent ? "最近使用优先" : "手动排序") + $"    ·    战备栏显示 {p.Limit} 条";
            list.Children.Clear();
            foreach (var c in p.Commands) list.Children.Add(CommandLine(c));
            if (p.Commands.Count == 0)
            {
                var empty = Text("还没有指令，点击「新建指令」添加应用。", 14, "Muted");
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(empty.Space(0, 100));
            }
        }

        Border CommandLine(Command c)
        {
            var line = TableGrid();
            line.Height = 63;
            var grip = line.At(new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeNS, ToolTip = "拖动排序" });
            var dots = new Canvas { Width = 10, Height = 16 };
            for (int i = 0; i < 6; i++)
            {
                var dot = new Ellipse { Width = 3, Height = 3, Fill = B("#767B84") };
                Canvas.SetLeft(dot, (i % 2) * 6); Canvas.SetTop(dot, (i / 2) * 6);
                dots.Children.Add(dot);
            }
            grip.Children.Add(dots);
            var identity = Columns(36, 0);
            identity.At(Picture(Icons.Get(c), 32));
            identity.At(Text(c.Name, 14, "Ink", true).Space(11, 0, 8), 1);
            identity.ToolTip = c.Name + "\n" + c.Target;
            var keys = Row();
            foreach (char ch in c.Keys)
            {
                keys.Children.Add(new Border { Width = 22, Height = 26, Background = B("#35393F"),
                    CornerRadius = new CornerRadius(5), Child = Arrow(ch, 13, B("#EDEFF2")) }.Space(0, 0, 3));
            }
            var edit = Button(identity, () => Edit(c));
            edit.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            edit.Background = Brushes.Transparent; edit.Padding = new Thickness(0); edit.Height = 46;
            AutomationProperties.SetName(edit, "编辑 " + c.Name + " " + c.Keys);
            line.At(edit, 1);
            line.At(keys, 2);
            keys.Cursor = Cursors.Hand;
            keys.MouseLeftButtonUp += (s, e) => Edit(c);
            if (!c.Enabled) { identity.Opacity = .42; keys.Opacity = .42; }
            var enabled = new CheckBox { IsChecked = c.Enabled, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(enabled, "启用 " + c.Name);
            enabled.Click += (s, e) =>
            {
                Commit(p => p.Commands.First(x => x.Id == c.Id).Enabled = enabled.IsChecked == true);
                Refresh();
            };
            line.At(enabled, 3);
            var actions = Row(Small("\uE70F", "编辑指令", () => Edit(c)));
            var more = Small("\uE712", "更多操作", null);
            actions.Children.Add(more);
            var menu = new ContextMenu();
            int index = host.P.Commands.FindIndex(x => x.Id == c.Id);
            void ActionItem(string label, Action action, bool available = true)
            {
                var item = new MenuItem { Header = label, IsEnabled = available };
                item.Click += (s, e) => action();
                menu.Items.Add(item);
            }
            ActionItem("上移", () => Move(c, index - 1), index > 0);
            ActionItem("下移", () => Move(c, index + 1), index < host.P.Commands.Count - 1);
            menu.Items.Add(new Separator());
            ActionItem("删除指令…", () => Remove(c));
            more.Click += (s, e) => { menu.PlacementTarget = more; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true; };
            line.ContextMenu = menu;
            line.At(actions, 4);
            var border = new Border { Child = line, BorderBrush = B("Line"), BorderThickness = new Thickness(0, 1, 0, 0), AllowDrop = true };
            Point? drag = null;
            grip.MouseLeftButtonDown += (s, e) => { drag = e.GetPosition(grip); grip.CaptureMouse(); };
            grip.MouseLeftButtonUp += (s, e) => { drag = null; grip.ReleaseMouseCapture(); };
            grip.MouseMove += (s, e) =>
            {
                if (!drag.HasValue || e.LeftButton != MouseButtonState.Pressed ||
                    Math.Abs(e.GetPosition(grip).Y - drag.Value.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                drag = null; grip.ReleaseMouseCapture();
                DragDrop.DoDragDrop(grip, new DataObject("Recall.Row", c.Id), DragDropEffects.Move);
            };
            border.DragOver += (s, e) =>
            {
                if (!e.Data.GetDataPresent("Recall.Row")) return;
                e.Effects = DragDropEffects.Move;
                border.BorderBrush = B("Accent");
                var pos = e.GetPosition(scroller);
                if (pos.Y < 22) scroller.LineUp();
                if (pos.Y > scroller.ActualHeight - 22) scroller.LineDown();
            };
            border.DragLeave += (s, e) => border.BorderBrush = B("Line");
            border.Drop += (s, e) =>
            {
                border.BorderBrush = B("Line");
                var id = e.Data.GetData("Recall.Row") as string;
                var item = host.P.Commands.FirstOrDefault(x => x.Id == id);
                if (item != null && item.Id != c.Id) Move(item, index);
            };
            return border;
        }

        void Move(Command c, int to)
        {
            Commit(p =>
            {
                var item = p.Commands.First(x => x.Id == c.Id);
                p.Commands.Remove(item);
                p.Commands.Insert(to, item);
            });
            Refresh();
        }

        void Remove(Command c)
        {
            host.Pause();
            try
            {
                if (MessageBox.Show(this, $"确定删除「{c.Name}」的指令？应用本身会保留。", "删除指令",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    Commit(p => p.Commands.RemoveAll(x => x.Id == c.Id));
                    Refresh();
                }
            }
            finally { host.Resume(); }
        }

        void Edit(Command c)
        {
            host.Pause();
            bool saved = false;
            try { saved = new Editor(host, c) { Owner = this }.ShowDialog() == true; }
            finally { host.Resume(); }
            if (saved || !onGeneral) ShowPage(false);
            if (saved && c == null) scroller.ScrollToEnd();
        }

        bool Commit(Action<Profile> change)
        {
            try { host.Change(change); return true; }
            catch (Exception e) { MessageBox.Show(this, e.Message, "无法保存设置", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
        }
    }
}
