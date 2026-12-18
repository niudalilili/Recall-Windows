using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Recall.UI;

namespace Recall
{
    internal sealed partial class Settings
    {
        static void Setting(StackPanel group, string label, FrameworkElement control, double height = 43)
        {
            var row = Columns(0, -1);
            row.Height = height;
            row.At(Text(label));
            control.VerticalAlignment = VerticalAlignment.Center;
            control.HorizontalAlignment = HorizontalAlignment.Right;
            AutomationProperties.SetName(control, label);
            row.At(control, 1);
            group.Children.Add(new Border { Child = row, BorderBrush = B("Line"),
                BorderThickness = new Thickness(0, group.Children.Count > 0 ? 1 : 0, 0, 0) });
        }

        static StackPanel Group(StackPanel parent, string title)
        {
            parent.Children.Add(Text(title, 13, "Muted", true).Space(0, 5, 0, 9));
            var pane = new StackPanel();
            parent.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = B("Tile"), Child = pane.Space(17, 0, 17) }.Space(0, 0, 0, 13));
            return pane;
        }

        void General()
        {
            page.At(Text("设置自动保存   ·   Backspace / Delete 撤销一步   ·   Esc 收起战备栏", 13, "Muted").Space(0, 0, 0, 8), 0, 1);
            var body = new StackPanel();
            var scroll = Scroll(body.Space(0, 0, 6));
            var wrap = new Grid();
            Grid.SetRowSpan(wrap, 2);
            wrap.At(scroll);
            page.At(wrap, 0, 2);
            var usual = Group(body, "启动和显示");
            var login = new CheckBox { IsChecked = Shell.RunAtLogin };
            login.Click += (s, e) =>
            {
                try { Shell.RunAtLogin = login.IsChecked == true; }
                catch (Exception ex) { login.IsChecked = Shell.RunAtLogin; MessageBox.Show(this, ex.Message, "无法更改自启设置"); }
            };
            Setting(usual, "登录 Windows 时启动", login);
            var hotkey = Button(Row(Text(host.Shortcut, 13, "Accent", true), Glyph("\uE70F", 13, "Muted").Space(13)), RecordKey);
            Setting(usual, "全局快捷键", hotkey);
            if (host.Keys.Error != null) usual.Children.Add(Text(host.Keys.Error, 13, "Alert").Space(0, 0, 0, 12));

            var recent = Button("最近使用", null);
            var manual = Button("手动排序", null);
            void SelectOrder()
            {
                foreach (var button in new[] { recent, manual })
                {
                    var active = (button == recent) == host.P.Recent;
                    button.Background = active ? B("#4A4D52") : Brushes.Transparent;
                    button.Foreground = active ? B("Accent") : B("Muted");
                    button.Height = 29; button.Width = 88;
                }
            }
            recent.Click += (s, e) => { Commit(p => p.Recent = true); SelectOrder(); };
            manual.Click += (s, e) => { Commit(p => p.Recent = false); SelectOrder(); };
            SelectOrder();
            Setting(usual, "显示顺序", new Border { Background = B("Rail"), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(3), Child = Row(recent, manual) });
            var count = Text("", 14, "Ink", true);
            count.TextAlignment = TextAlignment.Center; count.Width = 59;
            var subtract = Small("\uE738", "减少一条", null);
            var add = Small("\uE710", "增加一条", null);
            void Number(int amount)
            {
                if (amount != 0) Commit(p => p.Limit += amount);
                count.Text = host.P.Limit + " 条";
                subtract.IsEnabled = host.P.Limit > 1;
                add.IsEnabled = host.P.Limit < 8;
            }
            subtract.Click += (s, e) => Number(-1);
            add.Click += (s, e) => Number(1);
            Number(0);
            var stepper = Row(subtract, count, add);
            stepper.ToolTip = "只限制显示数量，仍会匹配全部已启用指令。";
            Setting(usual, "显示数量", stepper);

            var look = Group(body, "外观");
            var preview = new Grid { Width = 312, Height = 54 };
            var footer = new TextBox { Text = host.P.Footer, Width = 244 };
            var chars = Text("", 12, "Muted");
            chars.TextAlignment = TextAlignment.Right; chars.Width = 58;
            int opacity = host.P.Transparency;
            void Preview()
            {
                var line = Profile.NormalizeFooter(footer.Text);
                chars.Text = new System.Globalization.StringInfo(line).LengthInTextElements + " / 12";
                preview.Children.Clear();
                preview.At(HudCard.Footer(line, opacity, out _));
            }
            void Percentage(string title, int value, int max, Action<Profile, int> set)
            {
                var label = Text(value + "%", 13, "Muted");
                label.Width = 52; label.TextAlignment = TextAlignment.Right;
                var slider = new Slider { Maximum = max, Value = value, Minimum = 0, Width = 250, TickFrequency = max == 60 ? 2 : 1 };
                AutomationProperties.SetName(slider, title);
                slider.ValueChanged += (s, e) =>
                {
                    var number = (int)Math.Round(e.NewValue);
                    label.Text = number + "%";
                    if (max == 100) { opacity = number; Preview(); }
                    if (!slider.IsMouseCaptureWithin) Commit(p => set(p, number));
                };
                slider.LostMouseCapture += (s, e) => Commit(p => set(p, (int)Math.Round(slider.Value)));
                Setting(look, title, Row(slider, label));
            }
            Percentage("背景压暗", host.P.Dim, 60, (p, n) => p.Dim = n);
            Percentage("面板透明度", host.P.Transparency, 100, (p, n) => p.Transparency = n);
            footer.TextChanged += (s, e) => Preview();
            footer.GotKeyboardFocus += (s, e) => host.Pause();
            void FinishFooter()
            {
                var value = Profile.NormalizeFooter(footer.Text);
                if (value != host.P.Footer) Commit(p => p.Footer = value);
                footer.Text = host.P.Footer;
                if (host.Editing) host.Resume();
            }
            footer.LostKeyboardFocus += (s, e) => FinishFooter();
            footer.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; hotkey.Focus(); } };
            Setting(look, "底栏文字", Row(footer, chars));
            Preview();
            Setting(look, "底栏预览", new Border { Child = preview, CornerRadius = new CornerRadius(8),
                Background = new LinearGradientBrush(Color.FromRgb(135, 143, 161), Color.FromRgb(74, 83, 101), 40) }, 62);
            var motion = new CheckBox { IsChecked = host.P.Animate };
            motion.Click += (s, e) => { Commit(p => p.Animate = motion.IsChecked == true); motion.IsChecked = host.P.Animate; };
            Setting(look, "待机漂浮与进退场动画", motion);
        }

        void RecordKey()
        {
            var dialog = new Window { Owner = this, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
            Setup(dialog, "设置全局快捷键", 452, 265);
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var body = new StackPanel().Space(23, 18, 23);
            dialog.Content = body;
            body.Children.Add(Text("按下新的快捷键", 19, "Ink", true));
            var captured = Text(host.Shortcut, 18, "Accent", true);
            captured.HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(new Border { Child = captured, Height = 54, CornerRadius = new CornerRadius(8), Background = B("Rail") }.Space(0, 12, 0, 7));
            var hint = Text("Esc 取消，也可以恢复默认组合。", 12, "Muted");
            hint.Height = 42; hint.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(hint);
            int mods = host.P.Modifiers, vk = host.P.VirtualKey;
            void Choose(int flags, int code)
            {
                mods = flags; vk = code;
                captured.Text = HotKeys.Display(mods, vk);
                hint.Text = mods == 0 ? "单键会占用其他应用中的同一个按键。" : "点击保存后，全局快捷键立即生效。";
                hint.Foreground = B(mods == 0 ? "Alert" : "Muted");
            }
            var buttons = Columns(0, -1, -1);
            var original = buttons.At(Button("恢复默认", () => Choose(6, 32)));
            original.HorizontalAlignment = HorizontalAlignment.Left;
            buttons.At(Button("取消", dialog.Close), 1);
            buttons.At(Button("保存", () =>
            {
                if (mods == 0 && (vk < 112 || vk > 135) &&
                    MessageBox.Show(dialog, "Recall 将一直占用 " + captured.Text + "。确认使用单键？", "全局快捷键",
                        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                if (!host.Keys.Register(mods, vk))
                {
                    hint.Text = host.Keys.Error;
                    hint.Foreground = B("Alert");
                    return;
                }
                if (Commit(p => { p.Modifiers = mods; p.VirtualKey = vk; })) dialog.DialogResult = true;
            }, true).Space(8), 2);
            body.Children.Add(buttons);
            dialog.PreviewKeyDown += (s, e) =>
            {
                e.Handled = true;
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Escape) { dialog.Close(); return; }
                if (e.IsRepeat || new[] { Key.LeftAlt, Key.RightAlt, Key.LeftCtrl, Key.RightCtrl,
                    Key.LeftShift, Key.RightShift, Key.LWin, Key.RWin }.Contains(key)) return;
                int code = KeyInterop.VirtualKeyFromKey(key);
                if (code > 0 && code < 255) Choose((int)Keyboard.Modifiers, code);
            };
            host.Pause();
            try { dialog.ShowDialog(); }
            finally { host.Resume(); }
            ShowPage(true);
        }
    }
}
