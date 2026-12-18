using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Recall
{
    internal static class Shell
    {
        const string Apps = @"shell:AppsFolder\";
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "RecallWindows";
        static string LoginCommand => "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" /tray";

        public static bool RunAtLogin
        {
            get => string.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, RunName, null) as string,
                LoginCommand, StringComparison.OrdinalIgnoreCase);
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Run))
                {
                    if (value) key.SetValue(RunName, LoginCommand);
                    else if (RunAtLogin) key.DeleteValue(RunName, false);
                }
            }
        }

        public static bool IsTarget(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            if (target.StartsWith(Apps, StringComparison.Ordinal)) return target.Length > Apps.Length;
            var ext = Path.GetExtension(target);
            return Path.IsPathRooted(target) && (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase));
        }

        public static List<Command> Installed()
        {
            var results = new List<Command>();
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            try
            {
                foreach (dynamic item in folder.Items())
                {
                    try
                    {
                        string name = item.Name;
                        string id = item.Path;
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id)) continue;
                        string target = Path.IsPathRooted(id) && IsTarget(id) ? id : Apps + id;
                        results.Add(new Command { Name = name, Target = target });
                    }
                    catch (COMException) { }
                    finally { Marshal.ReleaseComObject(item); }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(folder);
                Marshal.ReleaseComObject(shell);
            }
            return results.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static Profile Examples()
        {
            var p = new Profile();
            List<Command> installed;
            try { installed = Installed(); } catch { installed = new List<Command>(); }
            void Add(string id, string name, string sequence, string fallback)
            {
                var item = installed.FirstOrDefault(c => c.Target.Equals(Apps + id, StringComparison.OrdinalIgnoreCase));
                if (item == null && !File.Exists(fallback)) return;
                p.Commands.Add(new Command { Name = name, Target = item?.Target ?? fallback, Keys = sequence });
            }
            string sys = Environment.SystemDirectory;
            Add("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", "终端", "↑↓→", Path.Combine(sys, @"WindowsPowerShell\v1.0\powershell.exe"));
            Add("Microsoft.VisualStudioCode", "Visual Studio Code", "↑↓←", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\Code.exe"));
            Add("MSEdge", "Microsoft Edge", "↓→↑", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"));
            Add("Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "记事本", "←←↓↑", Path.Combine(sys, "notepad.exe"));
            Add("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "媒体播放器", "↑→↓↓", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Media Player\wmplayer.exe"));
            Add("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "计算器", "→↑→", Path.Combine(sys, "calc.exe"));
            return p;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ExecuteInfo
        {
            public int size, mask;
            public IntPtr hwnd;
            public string verb, file, args, directory;
            public int show;
            public IntPtr instance, pidl, className, classKey;
            public int hotkey;
            public IntPtr icon, process;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint flags, IntPtr attributes);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool ShellExecuteEx(ref ExecuteInfo info);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int GetApplicationUserModelId(IntPtr process, ref uint size, StringBuilder id);
        delegate bool WindowCallback(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref uint size);

        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IActivationManager
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId,
                [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint pid);
        }
        [DllImport("ole32.dll")]
        static extern int CoAllowSetForegroundWindow([MarshalAs(UnmanagedType.IUnknown)] object obj, IntPtr reserved);

        static bool ActivatePackage(string id)
        {
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"));
            var manager = (IActivationManager)Activator.CreateInstance(type);
            try
            {
                CoAllowSetForegroundWindow(manager, IntPtr.Zero);
                return manager.ActivateApplication(id, null, 0, out _) >= 0;
            }
            finally { Marshal.ReleaseComObject(manager); }
        }

        static bool ActivateOpenWindow(string target)
        {
            bool byId = target.StartsWith(Apps, StringComparison.Ordinal);
            if (!byId && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            string expected = byId ? target.Substring(Apps.Length) : target;
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, unused) =>
            {
                if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4) != IntPtr.Zero) return true;
                if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(hwnd, out uint pid);
                var handle = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
                if (handle == IntPtr.Zero) return true;
                try
                {
                    uint capacity = 1024;
                    var name = new StringBuilder((int)capacity);
                    bool ok = byId ? GetApplicationUserModelId(handle, ref capacity, name) == 0
                        : QueryFullProcessImageName(handle, 0, name, ref capacity);
                    if (!ok || !expected.Equals(name.ToString(), StringComparison.OrdinalIgnoreCase)) return true;
                    found = hwnd;
                    return false;
                }
                finally { CloseHandle(handle); }
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (IsIconic(found)) ShowWindowAsync(found, 9);
            return SetForegroundWindow(found);
        }

        public static void Launch(string target)
        {
            if (!IsTarget(target)) throw new FileNotFoundException();
            if (ActivateOpenWindow(target)) return;
            if (!target.StartsWith(Apps, StringComparison.Ordinal))
            {
                if (!File.Exists(target)) throw new FileNotFoundException();
                using (Process.Start(new ProcessStartInfo(target) { UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(target) })) { }
                return;
            }
            if (target.Contains("!"))
            {
                try { if (ActivatePackage(target.Substring(Apps.Length))) return; }
                catch (COMException) { /* A shell item may still resolve through Explorer. */ }
            }
            // Use a shell item to retain Start menu launch semantics.
            if (SHParseDisplayName(target, IntPtr.Zero, out var pidl, 0, IntPtr.Zero) < 0 || pidl == IntPtr.Zero)
                throw new FileNotFoundException();
            try
            {
                var info = new ExecuteInfo { size = Marshal.SizeOf(typeof(ExecuteInfo)), mask = 0x504, pidl = pidl, show = 1 };
                if (!ShellExecuteEx(ref info)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { Marshal.FreeCoTaskMem(pidl); }
        }
    }

    internal static class Icons
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IImageFactory
        {
            [PreserveSig] int GetImage(System.Drawing.Size size, uint flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid id, out IImageFactory item);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();
        public static BitmapSource Brand { get; } = Decode(Resource("Recall.png"));
        public static Stream Resource(string name) => typeof(Icons).Assembly.GetManifestResourceStream(name);
        static BitmapSource Decode(Stream input)
        {
            using (input)
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.StreamSource = input;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
        }

        public static BitmapSource Get(Command cmd)
        {
            var key = cmd.Icon ?? cmd.Target;
            if (string.IsNullOrEmpty(key)) return Brand;
            if (cache.TryGetValue(key, out var cached)) return cached;
            BitmapSource img = null;
            if (cmd.Icon != null)
            {
                try { img = Decode(new MemoryStream(Convert.FromBase64String(cmd.Icon))); }
                catch { /* A corrupt custom image must not prevent launching. */ }
            }
            if (img == null)
            {
                try { img = FromShell(cmd.Target); } catch (Exception) { }
            }
            if (cache.Count >= 256) cache.Clear();
            return cache[key] = img ?? Brand;
        }

        static BitmapSource FromShell(string path)
        {
            var iid = typeof(IImageFactory).GUID;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) < 0) return null;
            try
            {
                if (item.GetImage(new System.Drawing.Size(96, 96), 5, out var handle) < 0) return null;
                try
                {
                    var b = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    int stride = b.PixelWidth * 4;
                    var px = new byte[stride * b.PixelHeight];
                    b.CopyPixels(px, stride, 0);
                    bool alpha = false;
                    for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { alpha = true; break; }
                    var result = BitmapSource.Create(b.PixelWidth, b.PixelHeight, 96, 96,
                        alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, px, stride);
                    result.Freeze();
                    return result;
                }
                finally { DeleteObject(handle); }
            }
            finally { Marshal.ReleaseComObject(item); }
        }

        public static string Import(string file)
        {
            if (new FileInfo(file).Length > 24 * 1024 * 1024) throw new InvalidDataException("请选择小于 24 MB 的图片。");
            using (var stream = File.OpenRead(file))
            {
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
                if (frame.PixelWidth != frame.PixelHeight) throw new InvalidDataException("请选择宽高相同的正方形图片。");
                if (frame.PixelWidth > 8192) throw new InvalidDataException("请使用边长不超过 8192 像素的图片。");
                double scale = Math.Min(1, 192.0 / frame.PixelWidth);
                BitmapSource bitmap = frame;
                if (scale < 1) bitmap = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bitmap));
                using (var ms = new MemoryStream())
                {
                    png.Save(ms);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }
    }
}
