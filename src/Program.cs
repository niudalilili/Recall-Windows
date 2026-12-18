using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Recall for Windows")]
[assembly: AssemblyProduct("Recall for Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Recall
{
    internal sealed class HotKeys : IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr handle, int id, int modifiers, int key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr handle, int id);
        readonly HwndSource window;
        readonly Action trigger;
        public bool Active { get; private set; }
        public string Error { get; private set; }

        public HotKeys(Action onPress)
        {
            trigger = onPress;
            window = new HwndSource(new HwndSourceParameters("Recall.Windows.HotKey")
                { WindowStyle = unchecked((int)0x80000000), Width = 0, Height = 0, ExtendedWindowStyle = 0x80 });
            window.AddHook(Receive);
        }

        IntPtr Receive(IntPtr w, int message, IntPtr id, IntPtr data, ref bool handled)
        {
            if (message == 0x312 && id.ToInt32() == 1 && Active)
            {
                handled = true;
                trigger();
            }
            return IntPtr.Zero;
        }

        public static string Display(int mods, int vk)
        {
            var key = KeyInterop.KeyFromVirtualKey(vk);
            string name = Command.Arrow(key) ?? (key == Key.Space ? "Space" :
                key >= Key.D0 && key <= Key.D9 ? (vk - 48).ToString() : key.ToString());
            return ((mods & 2) != 0 ? "Ctrl + " : "") + ((mods & 4) != 0 ? "Shift + " : "")
                + ((mods & 1) != 0 ? "Alt + " : "") + ((mods & 8) != 0 ? "Win + " : "") + name;
        }

        public bool Register(int mods, int vk)
        {
            Stop();
            Active = RegisterHotKey(window.Handle, 1, mods | 0x4000, vk);
            Error = Active ? null : Display(mods, vk) + " 已被占用或由系统保留，请更换快捷键。";
            return Active;
        }

        public void Stop()
        {
            if (Active) UnregisterHotKey(window.Handle, 1);
            Active = false;
        }

        public void Dispose() { Stop(); window.Dispose(); }
    }

    internal sealed class Host : IDisposable
    {
        public readonly Profiles Store;
        public Profile P => Store.Current;
        public readonly HotKeys Keys;
        public string Shortcut => HotKeys.Display(P.Modifiers, P.VirtualKey);
        readonly Overlay hud;
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem summon;
        System.Drawing.Icon icon;
        Settings settings;
        public bool Editing { get; private set; }

        public Host(Profiles store)
        {
            Store = store;
            Keys = new HotKeys(Toggle);
            hud = new Overlay(Recent) { ReportFailure = Alert };
        }

        public void Start(bool showSettings)
        {
            var menu = new Forms.ContextMenuStrip();
            summon = new Forms.ToolStripMenuItem("呼出战备栏");
            summon.Click += (s, e) => Later(Toggle);
            menu.Items.Add(summon);
            menu.Items.Add("设置…", null, (s, e) => Later(ShowSettings));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出 Recall", null, (s, e) => Later(() => Application.Current.Shutdown()));
            using (var stream = Icons.Resource("Recall.ico"))
            using (var original = new System.Drawing.Icon(stream, 32, 32))
                icon = (System.Drawing.Icon)original.Clone();
            tray = new Forms.NotifyIcon { Icon = icon, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Later(Toggle); };
            Resume();
            SystemEvents.DisplaySettingsChanged += Reset;
            SystemEvents.SessionSwitch += Reset;
            SystemEvents.PowerModeChanged += Reset;
            if (showSettings || !Keys.Active) ShowSettings();
            foreach (var cmd in P.Commands.Where(c => c.Enabled).Take(8)) Icons.Get(cmd);
        }

        static void Later(Action action) => Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, action);
        void Reset(object sender, EventArgs e) => Later(hud.Reset);
        public void Toggle()
        {
            if (!Editing) hud.Toggle(P);
        }

        public void ShowSettings()
        {
            if (Editing) return;
            hud.Reset();
            if (settings == null)
            {
                settings = new Settings(this);
                settings.Closed += (s, e) =>
                {
                    settings = null;
                    if (Editing && !Application.Current.Dispatcher.HasShutdownStarted) Resume();
                };
                settings.Show();
            }
            if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
            settings.Activate();
            Shell.SetForegroundWindow(new WindowInteropHelper(settings).Handle);
        }

        public void Pause()
        {
            Editing = true;
            Keys.Stop();
            hud.Reset();
        }

        public void Resume()
        {
            Editing = false;
            Keys.Register(P.Modifiers, P.VirtualKey);
            if (tray != null)
            {
                tray.Text = "Recall  ·  " + (Keys.Active ? Shortcut : "快捷键不可用，请打开设置");
                summon.ShortcutKeyDisplayString = Keys.Active ? Shortcut : "";
            }
        }

        public void Alert(string text)
        {
            tray?.ShowBalloonTip(3500, "Recall", text, Forms.ToolTipIcon.Warning);
        }

        public void Change(Action<Profile> edit)
        {
            var next = P.Copy();
            edit(next);
            Store.Save(next);
        }

        void Recent(Command command, long timestamp)
        {
            var match = P.Commands.FirstOrDefault(c => c.Id == command.Id && c.Target == command.Target);
            if (match == null || match.LastUsed >= timestamp) return;
            try { Change(p => p.Commands.First(c => c.Id == command.Id).LastUsed = timestamp); }
            catch (Exception e) { Alert("最近使用记录保存失败。\n" + e.Message); }
        }

        public void Dispose()
        {
            SystemEvents.DisplaySettingsChanged -= Reset;
            SystemEvents.SessionSwitch -= Reset;
            SystemEvents.PowerModeChanged -= Reset;
            Keys.Dispose();
            if (tray != null)
            {
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
                icon.Dispose();
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RecallWindows.Open.v1", out bool first))
            {
                if (!first) { wake.Set(); return 0; }
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    UI.Init(app);
                    var store = new Profiles(Profiles.Home);
                    bool firstRun = store.FirstRun;
                    store.Load();
                    using (var host = new Host(store))
                    {
                        var wait = ThreadPool.RegisterWaitForSingleObject(wake, (o, timedOut) =>
                            app.Dispatcher.BeginInvoke(new Action(host.ShowSettings)), null, Timeout.Infinite, false);
                        try
                        {
                            host.Start((firstRun && !args.Contains("/tray")) || args.Contains("/settings"));
                            return app.Run();
                        }
                        finally { wait.Unregister(null); }
                    }
                }
                catch (Exception e)
                {
                    Directory.CreateDirectory(Profiles.Home);
                    File.WriteAllText(Path.Combine(Profiles.Home, "error.log"), e.ToString());
                    MessageBox.Show($"Recall 无法运行。\n{e.Message}\n\n配置和错误记录位于\n{Profiles.Home}",
                        "Recall", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
            }
        }
    }
}
