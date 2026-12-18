// Opt-in Windows desktop smoke test. Keyboard input is sent only while our own test window is foreground.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using static Recall.Checks;

namespace Recall
{
    internal static class Live
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        struct Input
        {
            [FieldOffset(0)] public int type;
            [FieldOffset(8)] public ushort vk;
            [FieldOffset(12)] public uint flags;
        }
        [DllImport("user32.dll", SetLastError = true)] static extern int SendInput(int n, Input[] inputs, int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, [Out] int[] rect);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        delegate bool ChildCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, ChildCallback callback, IntPtr parameter);

        static bool IsForeground(Process process)
        {
            var active = Shell.GetForegroundWindow();
            GetWindowThreadProcessId(active, out int pid);
            if (pid == process.Id) return true;
            // UWP apps can be embedded in an ApplicationFrameHost top-level window.
            bool found = false;
            if (active != IntPtr.Zero)
                EnumChildWindows(active, (child, param) =>
                {
                    GetWindowThreadProcessId(child, out int nested);
                    found = nested == process.Id;
                    return !found;
                }, IntPtr.Zero);
            return found;
        }
        static void ReportWindows()
        {
            foreach (var display in System.Windows.Forms.Screen.AllScreens) Console.WriteLine($"Display {display.DeviceName} {display.Bounds} work {display.WorkingArea}");
            foreach (var w in Application.Current.Windows.OfType<Window>().Where(w => w.IsVisible))
            {
                var hwnd = new WindowInteropHelper(w).Handle;
                int[] rect = new int[4];
                GetWindowRect(hwnd,rect);
                Console.WriteLine($"{w.Title} hwnd {hwnd} rect {string.Join(" ",rect)}, px {rect[2]-rect[0]} x {rect[3]-rect[1]}, actual {w.ActualWidth} x {w.ActualHeight}, DPI {GetDpiForWindow(hwnd)} / {VisualTreeHelper.GetDpi(w).PixelsPerInchX}");
            }
        }
        static void Type(Window target, params int[] codes)
        {
            var hwnd = new WindowInteropHelper(target).Handle;
            if (hwnd == IntPtr.Zero || Shell.GetForegroundWindow() != hwnd)
                throw new Exception("Input skipped. Test window is no longer in foreground.");
            var inputs = codes.Select(c => new Input { type = 1, vk = (ushort)Math.Abs(c),
                flags = (uint)((c < 0 ? 2 : 0) | (Math.Abs(c) >= 37 && Math.Abs(c) <= 40 ? 1 : 0)) }).ToArray();
            if (SendInput(inputs.Length, inputs, 40) != inputs.Length) throw new Exception("SendInput failed");
        }
        static Window Panel => Application.Current.Windows.OfType<Window>().Single(w => w.Title == "Recall · 战备就绪");
        static void CheckBounds(System.Windows.Forms.Screen screen)
        {
            var area = screen.WorkingArea;
            var handle = new WindowInteropHelper(Panel).Handle;
            double scale = GetDpiForWindow(handle) / 96.0;
            var rect = new int[4];
            GetWindowRect(handle, rect);
            Assert(Math.Abs(rect[2] - rect[0] - 330 * scale) < 2 && Math.Abs(rect[3] - rect[1] - 480 * scale) < 2
                && Math.Abs(rect[2] - area.Right + 8 * scale) < 2 && Math.Abs(rect[1] - area.Top - 8 * scale) < 2,
                "unclipped HUD " + screen.DeviceName);
            var shade = Application.Current.Windows.OfType<Window>().Single(w => w.Title == "Recall · 背景");
            GetWindowRect(new WindowInteropHelper(shade).Handle, rect);
            Assert(System.Drawing.Rectangle.FromLTRB(rect[0],rect[1],rect[2],rect[3]) == screen.Bounds, "shade bounds " + screen.DeviceName);
        }
        static async Task Until(Func<bool> test, int ms, string label)
        {
            var start = Stopwatch.StartNew();
            while (!test() && start.ElapsedMilliseconds < ms) await Task.Delay(15);
            Assert(test(), label + " (" + start.ElapsedMilliseconds + "ms)");
        }

        public static int Run(Application app)
        {
            var profile = Shell.Examples();
            foreach (var c in profile.Commands) Icons.Get(c);
            int exit = 1;
            var host = new Window { Title = "Recall · 输入测试", Width = 420, Height = 150,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = UI.B("Page"),
                Content = UI.Text("正在测试 Recall 快捷键与战备栏…").Space(25) };
            var results = new List<Command>();
            var overlay = new Overlay((c, t) => results.Add(c)) { ReportFailure = Console.WriteLine };
            using (var keys = new HotKeys(() =>
            {
                Console.WriteLine("Hotkey received");
                overlay.Toggle(profile);
                Console.WriteLine($"Panel {new WindowInteropHelper(Panel).Handle}, active {Panel.IsActive}, foreground {Shell.GetForegroundWindow()}, visible {Panel.IsVisible}, listening {overlay.Open}");
            }))
            {
                host.ContentRendered += async (s, e) =>
                {
                    try
                    {
                        Assert(keys.Register(6, 32), "register Ctrl+Shift+Space");
                        using (var conflict = new HotKeys(() => { }))
                            Assert(!conflict.Register(6, 32), "reject occupied shortcut");
                        var hwnd = new WindowInteropHelper(host).Handle;
                        // Register a dedicated test key to request activation via the Windows hotkey mechanism.
                        using (var focus = new HotKeys(() => { Shell.SetForegroundWindow(hwnd); host.Activate(); }))
                        {
                            Assert(focus.Register(0, 0x86), "register test F23");
                            var chord = new[] { new Input { type=1, vk=0x86 }, new Input { type=1, vk=0x86, flags=2 } };
                            Assert(SendInput(2, chord, 40) == 2, "registered F23 sent");
                            await Until(() => Shell.GetForegroundWindow() == hwnd, 1500, "test window activated");
                        }
                        await Task.Delay(75);
                        Type(host, 17, 16, 32, -32, -16, -17);
                        await Task.Delay(120);
                        Console.WriteLine($"Active {Panel.IsActive}, foreground {Shell.GetForegroundWindow()}, listening {overlay.Open}");
                        await Until(() => overlay.Open && Panel.IsActive, 1500, "global summon and focus");
                        await Task.Delay(550);
                        var card = (HudCard)Panel.Content;
                        ReportWindows();
                        Console.WriteLine($"Window {Panel.Left} {Panel.Top} {Panel.ActualWidth} x {Panel.ActualHeight}, card {card.ActualWidth} x {card.ActualHeight}, dpi {VisualTreeHelper.GetDpi(Panel).PixelsPerInchX}");
                        Assert(Math.Abs(card.ActualWidth - 282) < 1 && card.ActualHeight >= 176, "actual card size");
                        CheckBounds(System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(Panel).Handle));
                        Type(Panel, 38, -38, 37, -37);
                        await Until(() => overlay.Input == "↑", 650, "wrong direction keeps valid prefix");
                        Type(Panel, 40, -40, 8, -8, 40, -40);
                        await Until(() => overlay.Input == "↑↓", 650, "undo and retype");
                        Type(Panel, 27, -27);
                        await Until(() => !overlay.Open && Shell.GetForegroundWindow() == hwnd, 1000, "Esc restores focus");
                        Type(host, 17, 16, 32, -32, -16, -17);
                        await Until(() => overlay.Open && Panel.IsActive, 800, "re-entry during fade");
                        Type(Panel, 38, -38);
                        await Until(() => overlay.Input == "↑", 500, "key accepted before fade-in");
                        await Until(() => !overlay.Open, 6200, "idle timeout");
                        await Task.Delay(400);
                        foreach (var display in System.Windows.Forms.Screen.AllScreens)
                        {
                            if (!host.IsActive) throw new Exception("Test lost foreground.");
                            overlay.Toggle(profile, new System.Drawing.Point(display.Bounds.Left + 50,display.Bounds.Top + 50));
                            await Task.Delay(120);
                            ReportWindows();
                            CheckBounds(display);
                            overlay.Accept(System.Windows.Input.Key.Escape);
                            await Task.Delay(70);
                        }
                        profile.Animate = false;
                        profile.Dim = 0;
                        Type(host, 17, 16, 32, -32, -16, -17);
                        await Until(() => overlay.Open && Panel.IsActive, 900, "no-animation path");
                        host.Activate();
                        await Until(() => !overlay.Open && host.IsActive, 900, "focus loss");
                        if (Process.GetProcessesByName("CalculatorApp").Length == 0)
                        {
                            profile.Animate = true;
                            profile.Dim = 36;
                            Type(host, 17, 16, 32, -32, -16, -17);
                            await Until(() => overlay.Open && Panel.IsActive, 900, "ready for calculator");
                            Type(Panel, 39, -39, 38, -38, 39, -39);
                            await Until(() => results.Count == 1 && results[0].Name == "计算器", 5000, "hidden command launches");
                            await Until(() => Process.GetProcessesByName("CalculatorApp").Any(x => x.MainWindowHandle != IntPtr.Zero), 7000, "calculator window created");
                            var calc = Process.GetProcessesByName("CalculatorApp").First(x => x.MainWindowHandle != IntPtr.Zero);
                            try { await Until(() => IsForeground(calc), 2500, "calculator got focus"); }
                            finally { calc.CloseMainWindow(); }
                        }
                        exit = 0;
                    }
                    catch (Exception ex) { Console.Error.WriteLine(ex); }
                    finally { overlay.Reset(); app.Shutdown(); }
                };
                host.Show();
                app.Run();
            }
            return exit;
        }
    }
}
