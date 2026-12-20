// Settings profiles: named copies of the setup in engine\settings\profiles.
// A profile never holds Discord details, links, hotkeys, hive slot, movement speed or timers: those keys are left
// out when saving and ignored when loading. Loading only fills the unsaved changes. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WaggleHub.Services {
    public sealed class Profile { public string Name; public string Saved = ""; public string Description = ""; public string File; public Dictionary<string, string> Values = new Dictionary<string, string>(); }

    public sealed class Profiles {
        public static readonly string[] Sections = { "Gather", "Collect", "Boost", "Quests", "Planters", "Blender", "Shrine", "Settings" };
        static readonly Regex Skip = new Regex(@"^(Last|Gui)|Hotkey$|^(PrivServer|FallbackServer\d|PublicFallback|ReleaseChannel|HiveSlot|HiveBees|MoveSpeedNum|AlwaysOnTop|ShowOnPause|HideErrors|IgnoreIncorrectRobloxSettings|priorityListNumeric)$|^Stinger|webhook|token|url|link|passwor", RegexOptions.IgnoreCase);

        readonly SettingsStore _store;
        public string Dir { get; }
        public Profiles(SettingsStore store, string dir = null) { _store = store; Dir = dir ?? Path.Combine(Paths.Engine, @"settings\profiles"); }

        public bool IsProfileKey(string section, string key) => Sections.Contains(section) && !Skip.IsMatch(key) && _store.Default(section, key) != null;

        public List<string> Keys() => _store.DefaultIds.Where(id => { var p = id.Split(new[] { '|' }, 2); return IsProfileKey(p[0], p[1]); }).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        public string FileFor(string name) {
            var safe = Regex.Replace(Regex.Replace(name.Trim(), "[\\\\/:*?\"<>|]", "_"), @"\s+", " ").Trim(' ', '.');
            if (safe == "") safe = "Profile";
            return Path.Combine(Dir, safe + ".ini");
        }

        public Profile Read(string file) {
            var p = new Profile { Name = Path.GetFileNameWithoutExtension(file), File = file };
            var sec = "";
            foreach (var line in File.ReadAllLines(file)) {
                var t = line.Trim();
                if (t == "" || t.StartsWith(";") || t.StartsWith("#")) continue;
                var m = Regex.Match(line, @"^\s*\[(.+)\]\s*$");
                if (m.Success) { sec = m.Groups[1].Value; continue; }
                int i = line.IndexOf('='); if (i < 1) continue;
                var k = line.Substring(0, i).Trim(); var v = line.Substring(i + 1);
                if (sec == "Profile") { if (k == "Name") p.Name = v; else if (k == "Saved") p.Saved = v; else if (k == "Description") p.Description = v; }
                else if (IsProfileKey(sec, k)) p.Values[sec + "|" + k] = v;
            }
            return p;
        }

        public List<Profile> All() {
            if (!Directory.Exists(Dir)) return new List<Profile>();
            var list = new List<Profile>();
            foreach (var f in Directory.GetFiles(Dir, "*.ini")) { try { list.Add(Read(f)); } catch { } }
            return list.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>A setting as shown now (unsaved changes included).</summary>
        public string StoreGet(string section, string key) => _store.Get(section, key);

        public Profile Find(string name) => All().FirstOrDefault(p => p.Name == name);

        /// <summary>Writes a profile; values default to the setup as shown now (unsaved changes included).</summary>
        public string Write(string name, Dictionary<string, string> values = null, string file = null, string description = null, string header = null) {
            name = (name ?? "").Trim();
            if (name == "") throw new ArgumentException("Give the profile a name.");
            if (name.Length > 60) throw new ArgumentException("Keep the name under 60 characters.");
            if (values == null) { values = new Dictionary<string, string>(); foreach (var id in Keys()) { var p = id.Split(new[] { '|' }, 2); values[id] = _store.Get(p[0], p[1]); } }
            file = file ?? FileFor(name);
            Directory.CreateDirectory(Dir);
            var lines = new List<string> { "; " + (header ?? "Waggle Hub settings profile. It holds no Discord details, links, hotkeys or hive slot."), "[Profile]", "Name=" + name, "Saved=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            description = Regex.Replace(description ?? "", @"[\r\n]+", " ").Trim();   // one line in the ini
            if (description != "") { if (description.Length > 200) description = description.Substring(0, 200); lines.Add("Description=" + description); }
            foreach (var sec in Sections) {
                var keys = values.Keys.Where(k => k.StartsWith(sec + "|", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
                if (keys.Count == 0) continue;
                lines.Add("[" + sec + "]");
                foreach (var id in keys) { var k = id.Split(new[] { '|' }, 2)[1]; if (IsProfileKey(sec, k)) lines.Add(k + "=" + values[id]); }
            }
            File.WriteAllLines(file, lines, new UTF8Encoding(false));
            return file;
        }

        /// <summary>Loads a profile as unsaved changes; returns how many engine settings now differ from the saved ones.</summary>
        public int Use(Profile p) {
            foreach (var kv in p.Values) { var a = kv.Key.Split(new[] { '|' }, 2); if (IsProfileKey(a[0], a[1])) _store.Set(a[0], a[1], kv.Value); }
            return _store.PendingIds.Count(id => id.StartsWith("Main|", StringComparison.Ordinal));
        }

        public string Rename(Profile p, string newName) {
            newName = newName.Trim();
            if (newName == p.Name) return p.File;
            if (Find(newName) != null) throw new InvalidOperationException($"There is already a profile called '{newName}'.");
            var nf = FileFor(newName);
            if (File.Exists(nf) && !string.Equals(nf, p.File, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"There is already a profile file named '{Path.GetFileName(nf)}'.");
            var f = Write(newName, p.Values, nf, p.Description);
            if (!string.Equals(f, p.File, StringComparison.OrdinalIgnoreCase)) File.Delete(p.File);   // the same settings now live in the new file
            return f;
        }

        public string Copy(Profile p) {
            int n = 2; var name = p.Name + " (copy)";
            while (Find(name) != null) { name = $"{p.Name} (copy {n})"; n++; }
            Write(name, p.Values);
            return name;
        }

        /// <summary>Deleting sends the file to the Recycle Bin, so it can be brought back.</summary>
        public void Remove(Profile p) =>
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p.File, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    }
}
