using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Recall.UI;

namespace Recall
{
    internal sealed class Editor : Window
    {
        readonly Host host;
        readonly Command draft;
        readonly TextBox name;
        readonly TextBlock path, count, hint;
        readonly Button save, reset, undo, clear;
        readonly Image picture;
        readonly StackPanel slots, directions;
        readonly List<Button> arrows = new List<Button>();

        public Editor(Host host, Command source)
        {
            this.host = host;
            draft = source?.Copy() ?? new Command();
            string title = source == null ? "新建指令" : "编辑指令";
            Setup(this, title, 554, 543);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanMinimize;
            var body = new StackPanel().Space(25, 18, 25, 22);
            Content = Scroll(body);
            body.Children.Add(Text(title, 21, "Ink", true));
            var target = Columns(68, 0);
            picture = Picture(Icons.Get(draft), 46);
            target.At(picture);
            name = new TextBox { Text = draft.Name, MaxLength = 80, ToolTip = "显示名称" };
            name.TextChanged += (s, e) => { draft.Name = name.Text; Validate(); };
            path = Text(draft.Target.Length > 0 ? draft.Target : "请选择应用，或拖入 .exe / .lnk 文件", 12, "Muted");
            path.ToolTip = draft.Target;
            var details = new StackPanel { Children = { name, path.Space(1, 5) } };
            target.At(details.Space(4, 0, 3), 1);
            var box = new StackPanel();
            box.Children.Add(target);
            var buttons = Columns(-1, -1, 0, -1, -1);
            buttons.At(Button("选择应用", Choose));
            buttons.At(Button("浏览文件", Browse).Space(8), 1);
            buttons.At(Button("自定图标", ImageFile), 3);
            reset = buttons.At(Button("还原", () => { draft.Icon = null; Update(); }).Space(8), 4);
            box.Children.Add(buttons.Space(3, 13, 3));
            body.Children.Add(new Border { Child = box, CornerRadius = new CornerRadius(10), Background = B("Tile"), Padding = new Thickness(12) }.Space(0, 15));
            var caption = Columns(0, -1);
            caption.At(Text("方向指令", 15, "Ink", true));
            count = caption.At(Text("", 13, "Muted"), 1);
            body.Children.Add(caption.Space(1, 20, 1, 10));
            slots = Row();
            slots.HorizontalAlignment = HorizontalAlignment.Center;
            var entry = new Border { Child = slots, Height = 80, Focusable = true, Background = B("#101114"), CornerRadius = new CornerRadius(10) };
            entry.MouseDown += (s, e) => entry.Focus();
            body.Children.Add(entry);
            var controls = Columns(0, -1, -1);
            directions = controls.At(Row());
            foreach (char d in "↑↓←→")
            {
                var button = Button(Arrow(d, 15, B("Ink")), () => Append(d.ToString()));
                button.Width = 43; button.Padding = new Thickness(0);
                System.Windows.Automation.AutomationProperties.SetName(button, d.ToString());
                arrows.Add(button);
                directions.Children.Add(button.Space(0, 0, 8));
            }
            undo = controls.At(Button("撤销", Undo), 1);
            clear = controls.At(Button("清空", () => { draft.Keys = ""; Validate(); }).Space(8), 2);
            body.Children.Add(controls.Space(0, 11));
            hint = Text("", 12, "Muted"); hint.TextWrapping = TextWrapping.Wrap;
            hint.Height = 36;
            body.Children.Add(hint.Space(1, 9));
            var actions = Row(Button("取消", Close));
            save = Button("保存", Save, true);
            save.IsDefault = true; save.Width = 86;
            actions.Children.Add(save.Space(9));
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            body.Children.Add(new Border { Child = actions, BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = B("Line"), Padding = new Thickness(0, 14, 0, 0) });
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
                if (name.IsKeyboardFocusWithin || Keyboard.Modifiers != ModifierKeys.None) return;
                string d = Command.Arrow(e.Key);
                if (d == null && e.Key != Key.Delete && e.Key != Key.Back) return;
                e.Handled = true;
                if (e.IsRepeat) return;
                if (d != null) Append(d); else Undo();
            };
            Loaded += (s, e) => entry.Focus();
            AllowDrop = true;
            PreviewDragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            PreviewDrop += (s, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1) FromFile(files[0]);
                entry.Focus();
                e.Handled = true;
            };
            Update();
        }

        void Append(string key)
        {
            if (draft.Keys.Length < 8) draft.Keys += key;
            Validate();
        }

        void Undo()
        {
            if (draft.Keys.Length > 0) draft.Keys = draft.Keys.Substring(0, draft.Keys.Length - 1);
            Validate();
        }

        void Choose()
        {
            try
            {
                var picker = new AppPicker { Owner = this };
                if (picker.ShowDialog() == true) Pick(picker.Selected.Name, picker.Selected.Target);
            }
            catch (Exception ex) { Warn("无法读取开始菜单，请浏览文件。" + ex.Message); }
        }

        void Browse()
        {
            var picker = new OpenFileDialog { Title = "选择应用或快捷方式",
                Filter = "应用与快捷方式|*.exe;*.lnk", DereferenceLinks = false, CheckFileExists = true };
            if (picker.ShowDialog(this) == true) FromFile(picker.FileName);
        }

        void FromFile(string file)
        {
            if (Shell.IsTarget(file) && File.Exists(file)) Pick(Path.GetFileNameWithoutExtension(file), file);
            else Warn("请选择 .exe 应用或 .lnk 快捷方式。");
        }

        void Pick(string label, string target)
        {
            draft.Target = target;
            name.Text = label;
            path.Text = target;
            path.ToolTip = target;
            Update();
        }

        void ImageFile()
        {
            var picker = new OpenFileDialog { Title = "选择正方形图标",
                Filter = "正方形图片|*.png;*.ico;*.jpg;*.jpeg;*.bmp", CheckFileExists = true };
            if (picker.ShowDialog(this) != true) return;
            try { draft.Icon = Icons.Import(picker.FileName); Update(); }
            catch (Exception e) { Warn(e is InvalidDataException ? e.Message : "无法读取所选图片。"); }
        }

        void Update()
        {
            picture.Source = Icons.Get(draft);
            reset.IsEnabled = draft.Icon != null;
            Validate();
        }

        void Warn(string message)
        {
            hint.Text = message;
            hint.Foreground = B("Alert");
        }

        void Validate()
        {
            int n = draft.Keys.Length;
            count.Text = n + " / 8";
            slots.Children.Clear();
            for (int i = 0; i < 8; ++i)
            {
                var slot = new Border { Height = 45, Width = 45, CornerRadius = new CornerRadius(7),
                    Background = B(i < n ? "Accent" : "Tile"), BorderThickness = new Thickness(1),
                    BorderBrush = i == n ? B("#9A9DA4") : Brushes.Transparent };
                if (i < n) slot.Child = Arrow(draft.Keys[i], 21, B("Rail"));
                slots.Children.Add(slot.Space(i == 0 ? 0 : 10));
            }
            var issue = draft.Issue(host.P.Commands);
            save.IsEnabled = !string.IsNullOrWhiteSpace(draft.Name) && Shell.IsTarget(draft.Target) && issue == null;
            arrows.ForEach(b => b.IsEnabled = n < 8);
            undo.IsEnabled = clear.IsEnabled = n > 0;
            hint.Foreground = B("Muted");
            hint.Text = n == 8 ? "已达到长度上限。按退格键可撤销最后一步。" : "按方向键或点击箭头录入，按退格键撤销。";
            if (issue != null && n != 0)
            {
                if (host.P.Commands.Any(c => c.Id != draft.Id && draft.Keys.StartsWith(c.Keys, StringComparison.Ordinal))) Warn(issue);
                else hint.Text = issue;
            }
            else if (n > 0 && !Shell.IsTarget(draft.Target)) hint.Text = "请选择要启动的应用。";
            else if (n > 0 && string.IsNullOrWhiteSpace(draft.Name)) hint.Text = "请填写显示名称。";
        }

        void Save()
        {
            try
            {
                host.Change(p =>
                {
                    draft.Name = draft.Name.Trim();
                    int index = p.Commands.FindIndex(x => x.Id == draft.Id);
                    if (index < 0) p.Commands.Add(draft);
                    else
                    {
                        var old = p.Commands[index];
                        draft.LastUsed = old.Target == draft.Target ? old.LastUsed : 0;
                        p.Commands[index] = draft;
                    }
                });
                DialogResult = true;
            }
            catch (Exception e) { Warn(e.Message); }
        }
    }

    internal sealed class AppPicker : Window
    {
        internal Command Selected;
        public AppPicker()
        {
            Setup(this, "选择应用", 474, 558);
            ResizeMode = ResizeMode.CanMinimize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var items = Shell.Installed();
            var body = Lines(36, 34, 0, 47);
            Content = body.Space(20, 20, 20, 13);
            var search = body.At(new TextBox { ToolTip = "搜索开始菜单中的应用" });
            var count = body.At(Text("", 12, "Muted"), 0, 1);
            var list = new StackPanel();
            var scroll = body.At(Scroll(list), 0, 2);
            void Select(Command c) { Selected = c; DialogResult = true; }
            void Filter()
            {
                string term = search.Text.Trim();
                var matches = items.Where(c => c.Name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                list.Children.Clear();
                count.Text = $"开始菜单中找到 {matches.Count} 个应用，输入名称搜索";
                // Load icons as the list scrolls into view, instead of opening every installed application file.
                foreach (var match in matches)
                {
                    var label = Columns(42, 0);
                    var icon = label.At(Picture(null, 26));
                    label.At(Text(match.Name), 1);
                    var row = Button(label, () => Select(match));
                    row.Tag = new Action(() => { if (icon.Source == null) icon.Source = Icons.Get(match); });
                    row.Height = 42; row.Background = Brushes.Transparent; row.Padding = new Thickness(2);
                    row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    row.ToolTip = match.Target;
                    list.Children.Add(row);
                }
                scroll.ScrollToTop();
                LoadVisible();
            }
            void LoadVisible()
            {
                int first = Math.Max(0, (int)(scroll.VerticalOffset / 42) - 1);
                int end = Math.Min(list.Children.Count, first + 14);
                for (int i = first; i < end; i++) ((Action)((Button)list.Children[i]).Tag)();
            }
            scroll.ScrollChanged += (s, e) => LoadVisible();
            search.TextChanged += (s, e) => Filter();
            search.KeyDown += (s, e) =>
            {
                if (list.Children.Count == 0) return;
                var first = (Button)list.Children[0];
                if (e.Key == Key.Enter) { e.Handled = true; first.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
                else if (e.Key == Key.Down) { e.Handled = true; first.Focus(); }
            };
            var cancel = body.At(Button("取消", Close), 0, 3);
            cancel.HorizontalAlignment = HorizontalAlignment.Right; cancel.IsCancel = true;
            Loaded += (s, e) => search.Focus();
            Filter();
        }
    }
}
