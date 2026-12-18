using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Recall
{
    // Only this temporary foreground window receives direction keys.
    internal sealed class Overlay
    {
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point point, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, [Out] int[] rect);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr w, int index, int value);

        readonly Window input = MakeWindow(true);
        readonly Window shade = MakeWindow(false);
        readonly DispatcherTimer deadline = new DispatcherTimer();
        readonly DispatcherTimer correction = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(340) };
        readonly DispatcherTimer leaving = new DispatcherTimer();
        readonly Action<Command, long> launched;
        readonly IntPtr handle, backdrop;
        IntPtr previous;
        Session session;
        HudCard card;
        TranslateTransform travel;
        ScaleTransform zoom;
        ModifierKeys held;
        bool animated, listening;
        int generation;
        public bool Open => listening;
        public string Input => session?.Input;

        static Window MakeWindow(bool focus)
        {
            var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true,
                Background = focus ? Brushes.Transparent : UI.B("#101010"), ShowActivated = focus,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual, Width = 1, Height = 1,
                Title = focus ? "Recall · 战备就绪" : "Recall · 背景", Focusable = focus };
            var hwnd = new WindowInteropHelper(w).EnsureHandle();
            // Hide both surfaces from Alt+Tab. The shade never takes focus or intercepts a click.
            SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x80 | (focus ? 0 : 0x08000020));
            return w;
        }

        public Overlay(Action<Command, long> onLaunch)
        {
            launched = onLaunch;
            handle = new WindowInteropHelper(input).Handle;
            backdrop = new WindowInteropHelper(shade).Handle;
            InputMethod.SetIsInputMethodEnabled(input, false);
            input.PreviewKeyDown += KeyDown;
            input.PreviewKeyUp += (s, e) => held &= Keyboard.Modifiers;
            input.MouseDown += (s, e) => Cancel();
            input.Deactivated += (s, e) =>
            {
                int current = generation;
                input.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (current == generation && listening && !input.IsActive) Cancel(false);
                }));
            };
            deadline.Tick += (s, e) => Cancel();
            correction.Tick += (s, e) => { correction.Stop(); if (listening) card.Refresh(); };
            leaving.Tick += (s, e) => Clear();
        }

        static void Position(IntPtr handle, int x, int y, int w, int h)
        {
            SetWindowPos(handle, new IntPtr(-1), x, y, w, h, 0x0010);
            // WM_DPICHANGED may rescale the first requested size using the previous screen's DPI.
            var rect = new int[4];
            if (GetWindowRect(handle, rect) && (rect[0] != x || rect[1] != y || rect[2] != x + w || rect[3] != y + h))
                SetWindowPos(handle, new IntPtr(-1), x, y, w, h, 0x0010);
        }

        static void Animate(Animatable target, DependencyProperty prop, double from, double to,
            int ms, int delay = 0, bool exit = false)
        {
            target.BeginAnimation(prop, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
                BeginTime = TimeSpan.FromMilliseconds(delay),
                EasingFunction = new CubicEase { EasingMode = exit ? EasingMode.EaseIn : EasingMode.EaseOut } });
        }

        static void Fade(UIElement target, double from, double to, int ms, int delay = 0)
        {
            target.Opacity = from;
            target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
                BeginTime = TimeSpan.FromMilliseconds(delay),
                EasingFunction = new CubicEase { EasingMode = to > 0 ? EasingMode.EaseOut : EasingMode.EaseIn } });
        }

        public void Toggle(Profile p, System.Drawing.Point? anchor = null)
        {
            if (listening)
            {
                if (p.Modifiers == 0) Accept(KeyInterop.KeyFromVirtualKey(p.VirtualKey));
                else Cancel();
                return;
            }
            Reset();
            previous = Shell.GetForegroundWindow();
            var pt = anchor ?? System.Windows.Forms.Cursor.Position;
            var screen = Screen.FromPoint(pt);
            var area = screen.WorkingArea;
            var bounds = screen.Bounds;
            double scale = GetDpiForMonitor(MonitorFromPoint(pt, 2), 0, out uint dpi, out _) == 0 ? dpi / 96d : 1;
            int Px(int n) => (int)Math.Round(n * scale);
            session = new Session(p, area.Height / scale);
            animated = p.Animate && SystemParameters.ClientAreaAnimation;
            listening = true;
            // WM_HOTKEY can jump ahead of the modifier key messages in our own queue.
            held = Keyboard.Modifiers | (ModifierKeys)p.Modifiers;
            double dim = session.Count > 0 ? p.Dim / 100d : 0;
            int height = Math.Max(1, session.Count) * 64 + 112;
            const int pad = 24, inset = HudCard.MarginSize - pad;
            int x = area.Right - Px(HudCard.CardWidth + pad * 2 + inset);
            int y = area.Top + Px(inset);

            if (dim > 0)
            {
                Position(backdrop, bounds.Left, bounds.Top, bounds.Width, bounds.Height);
                shade.Opacity = animated ? 0 : dim;
                shade.Show();
                if (animated) Fade(shade, 0, dim, 460);
            }
            // Give the keyboard focus to the window before loading the visual tree.
            Position(handle, x, y, Px(HudCard.CardWidth + pad * 2), Px(height + pad * 2));
            input.Show();
            Shell.SetForegroundWindow(handle);
            input.Activate();
            input.Focus();
            held |= Keyboard.Modifiers;
            card = new HudCard(p, session) { Margin = new Thickness(pad),
                RenderTransformOrigin = new Point(.5, .5) };
            travel = new TranslateTransform();
            zoom = new ScaleTransform();
            var drift = new TranslateTransform();
            card.RenderTransform = new TransformGroup { Children = { zoom, travel, drift } };
            input.Content = card;
            if (animated)
            {
                int delay = dim > 0 ? 105 : 0;
                Fade(card, 0, 1, 340, delay);
                travel.X = 16; travel.Y = -4; zoom.ScaleX = zoom.ScaleY = .97;
                Animate(travel, TranslateTransform.XProperty, 16, 0, 480, delay);
                Animate(travel, TranslateTransform.YProperty, -4, 0, 480, delay);
                Animate(zoom, ScaleTransform.ScaleXProperty, .97, 1, 480, delay);
                Animate(zoom, ScaleTransform.ScaleYProperty, .97, 1, 480, delay);
                Float(drift);
            }
            Restart(session.Count == 0 ? 2 : 5);
            int current = generation;
            input.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (current == generation && listening && Shell.GetForegroundWindow() != handle) Cancel(false);
            }));
        }

        static void Float(TranslateTransform t)
        {
            var random = new Random();
            double phase = random.NextDouble() * Math.PI * 2;
            var ax = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            var ay = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            for (int i = 0; i <= 132; ++i)
            {
                double progress = i / 132d;
                double angle = phase + 2 * Math.PI * progress;
                double r = Math.Min(1, 3 * Math.Pow(Math.Sin(Math.PI * progress), 2)) * 3.8;
                var time = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(16.5 * progress));
                ax.KeyFrames.Add(new LinearDoubleKeyFrame(r * Math.Cos(angle), time));
                ay.KeyFrames.Add(new LinearDoubleKeyFrame(r * Math.Sin(angle), time));
            }
            t.BeginAnimation(TranslateTransform.XProperty, ax);
            t.BeginAnimation(TranslateTransform.YProperty, ay);
        }

        void KeyDown(object sender, KeyEventArgs e)
        {
            if (!listening) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (e.IsRepeat) return;
            if ((Keyboard.Modifiers & ~held) != 0) { Cancel(); return; }
            if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LeftAlt || key == Key.RightAlt || key == Key.LWin || key == Key.RWin) return;
            held &= Keyboard.Modifiers;
            Accept(key);
        }

        internal void Accept(Key key)
        {
            if (!listening) return;
            correction.Stop();
            var arrow = Command.Arrow(key);
            if (session.Count == 0) { Cancel(); return; }
            if (key == Key.Back || key == Key.Delete) session.Undo();
            else if (arrow == null) { Cancel(); return; }
            else if (!session.Press(arrow))
            {
                card.Warn(arrow + "  方向有误");
                correction.Start();
                Restart(5);
                return;
            }
            card.Refresh();
            if (session.Hit == null) { Restart(5); return; }
            var command = session.Hit;
            int current = generation;
            long when = DateTime.UtcNow.Ticks;
            Leave(true);
            // The shell may block while another process starts. Keep the dismissal responsive.
            var worker = new Thread(() =>
            {
                string error = null;
                try { Shell.Launch(command.Target); }
                catch (FileNotFoundException) { error = "找不到应用，请重新选择"; }
                catch (Exception) { error = "无法启动，请检查应用"; }
                input.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (error == null)
                    {
                        if (current == generation && card != null && card.Opacity == 0) Clear();
                        launched(command, when);
                    }
                    else if (current == generation) Failure(command, error);
                }));
            }) { IsBackground = true };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        public Action<string> ReportFailure;
        void Failure(Command command, string error)
        {
            if (input.IsVisible && card != null)
            {
                leaving.Stop();
                shade.Hide();
                card.BeginAnimation(UIElement.OpacityProperty, null);
                card.Opacity = 1;
                card.Warn(error);
                leaving.Interval = TimeSpan.FromSeconds(2);
                leaving.Start();
            }
            else ReportFailure?.Invoke(command.Name + " · " + error);
        }

        void Restart(int seconds)
        {
            deadline.Stop();
            deadline.Interval = TimeSpan.FromSeconds(seconds);
            deadline.Start();
        }

        void Leave(bool hit)
        {
            listening = false; deadline.Stop(); correction.Stop();
            if (!animated || card.Opacity < .01)
            {
                if (!hit) { Clear(); return; }
                // Keep foreground ownership until the shell has accepted a rapid launch.
                shade.Hide();
                card.BeginAnimation(UIElement.OpacityProperty, null);
                card.Opacity = 0;
                leaving.Interval = TimeSpan.FromMilliseconds(600);
                leaving.Start();
                return;
            }
            int ms = hit ? 360 : 320;
            if (shade.IsVisible) Fade(shade, shade.Opacity, 0, ms * 9 / 10);
            Fade(card, card.Opacity, 0, ms);
            Animate(travel, TranslateTransform.XProperty, travel.X, 12, ms, 0, true);
            Animate(zoom, ScaleTransform.ScaleXProperty, zoom.ScaleX, .985, ms, 0, true);
            Animate(zoom, ScaleTransform.ScaleYProperty, zoom.ScaleY, .985, ms, 0, true);
            leaving.Interval = TimeSpan.FromMilliseconds(ms);
            leaving.Start();
        }

        void Cancel(bool restore = true)
        {
            if (!listening) return;
            if (restore && previous != IntPtr.Zero && Shell.GetForegroundWindow() == handle)
                Shell.SetForegroundWindow(previous);
            Leave(false);
        }

        void Clear()
        {
            leaving.Stop(); deadline.Stop(); correction.Stop();
            shade.BeginAnimation(UIElement.OpacityProperty, null);
            shade.Hide(); input.Hide();
            input.Content = null;
            card = null; session = null; listening = false;
        }

        public void Reset() { ++generation; Clear(); }
    }
}
