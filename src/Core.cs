// Windows adaptation of Recall/Core and HUDSnapshot. See NOTICE.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Input;

namespace Recall
{
    public sealed class Command
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string Target { get; set; } = "";
        public string Keys { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public long LastUsed { get; set; }
        public string Icon { get; set; }

        public Command Copy() => (Command)MemberwiseClone();

        public string Issue(IEnumerable<Command> commands)
        {
            if (string.IsNullOrEmpty(Keys)) return "请至少输入一个方向键。";
            if (Keys.Length > 8 || Keys.Any(k => !"↑↓←→".Contains(k)))
                return "指令只能包含 1 至 8 个方向键。";
            // Disabled rows still reserve their sequence when enabled again.
            foreach (var other in commands.Where(c => c.Id != Id))
            {
                if (Keys == other.Keys) return $"与「{other.Name}」的指令重复。";
                if (Keys.StartsWith(other.Keys, StringComparison.Ordinal)) return $"这组按键会先触发「{other.Name}」。";
                if (other.Keys.StartsWith(Keys, StringComparison.Ordinal)) return $"这是「{other.Name}」的开头，请继续输入。";
            }
            return null;
        }

        public static string Arrow(Key key)
        {
            switch (key)
            {
                case Key.Up: return "↑";
                case Key.Down: return "↓";
                case Key.Left: return "←";
                case Key.Right: return "→";
                default: return null;
            }
        }
    }

    public sealed class Profile
    {
        public List<Command> Commands { get; set; } = new List<Command>();
        public int Modifiers { get; set; } = 6; // Win32 MOD_CONTROL | MOD_SHIFT
        public int VirtualKey { get; set; } = 32;
        public bool Recent { get; set; } = true;
        public int Limit { get; set; } = 5;
        public int Dim { get; set; } = 36;
        public int Transparency { get; set; } = 22;
        public bool Animate { get; set; } = true;
        public string Footer { get; set; } = "愿自由与你同在";

        public Profile Copy()
        {
            var p = (Profile)MemberwiseClone();
            p.Commands = Commands.Select(c => c.Copy()).ToList();
            return p;
        }

        public static string NormalizeFooter(string value)
        {
            var line = string.Join(" ", (value ?? "").Split(new[] {'\r', '\n', '\t'}, StringSplitOptions.RemoveEmptyEntries));
            var parts = new StringInfo(line);
            return parts.LengthInTextElements > 12 ? parts.SubstringByTextElements(0, 12) : line;
        }

        public void Validate()
        {
            if (Commands == null || Commands.Any(c => c == null || string.IsNullOrWhiteSpace(c.Id)
                || string.IsNullOrWhiteSpace(c.Name) || !Shell.IsTarget(c.Target) || string.IsNullOrEmpty(c.Keys))
                || Commands.Select(c => c.Id).Distinct().Count() != Commands.Count)
                throw new InvalidDataException("指令数据不完整。");
            foreach (var command in Commands)
            {
                var issue = command.Issue(Commands);
                if (issue != null) throw new InvalidDataException(issue);
            }
            Limit = Math.Max(1, Math.Min(8, Limit));
            Dim = Math.Max(0, Math.Min(60, Dim));
            Transparency = Math.Max(0, Math.Min(100, Transparency));
            Footer = NormalizeFooter(Footer);
            if (VirtualKey < 1 || VirtualKey > 254 || (Modifiers & ~15) != 0) { Modifiers = 6; VirtualKey = 32; }
        }
    }

    internal sealed class Profiles
    {
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RecallWindows");
        readonly string file;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        public bool FirstRun => !File.Exists(file);
        public Profile Current { get; private set; }

        public Profiles(string folder)
        {
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "settings.json");
        }

        public void Load()
        {
            if (FirstRun) { Save(Shell.Examples()); return; }
            var data = File.ReadAllText(file, Encoding.UTF8);
            var parsed = json.Deserialize<Profile>(data);
            if (parsed == null || !data.Contains("\"Commands\"")) throw new InvalidDataException("无法读取指令列表。");
            parsed.Validate();
            Current = parsed;
        }

        public void Save(Profile p)
        {
            p.Validate();
            var contents = json.Serialize(p);
            if (contents.Length > json.MaxJsonLength) throw new IOException("配置文件太大，请减少自定义图标。");
            var tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, contents, new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(tmp, file, file + ".bak");
                else File.Move(tmp, file);
                Current = p;
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }

    internal sealed class Session
    {
        public sealed class Slot
        {
            public Command Item;
            public bool Active;
        }

        readonly List<Command> all;
        readonly List<Command> pinned;
        public string Input { get; private set; } = "";
        public Command Hit { get; private set; }
        public int Count => pinned.Count;
        public Session(Profile profile, double workHeight)
        {
            var enabled = profile.Commands.Where(c => c.Enabled);
            all = (profile.Recent ? enabled.OrderByDescending(c => c.LastUsed) : enabled).ToList();
            int fitting = Math.Max(1, (int)((workHeight - 112 - 64) / 64));
            pinned = all.Take(Math.Min(profile.Limit, fitting)).ToList();
        }

        public bool Press(string direction)
        {
            if (Hit != null) return false;
            string next = Input + direction;
            var match = all.FirstOrDefault(c => c.Keys.StartsWith(next, StringComparison.Ordinal));
            if (match == null) return false;
            Input = next;
            if (match.Keys == next) Hit = match;
            return true;
        }

        public void Undo()
        {
            if (Hit == null && Input.Length > 0) Input = Input.Substring(0, Input.Length - 1);
        }

        // Match the full set, keeping each surviving row anchored in its initial position.
        public IEnumerable<Slot> Slots()
        {
            var visible = all.Where(c => c.Keys.StartsWith(Input, StringComparison.Ordinal)).Take(Count).ToList();
            var newcomers = new Queue<Command>(visible.Except(pinned));
            foreach (var c in pinned)
            {
                var item = !visible.Contains(c) && newcomers.Count > 0 ? newcomers.Dequeue() : c;
                yield return new Slot { Item = item, Active = visible.Contains(item) };
            }
        }
    }
}
