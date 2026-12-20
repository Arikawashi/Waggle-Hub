// Settings with a list of unsaved changes. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using WaggleHub.Infrastructure;

namespace WaggleHub.Services {
    /// <summary>
    /// Rules:
    /// - a value is the unsaved change if there is one, else the file, else the engine's own default (read from its source);
    /// - changing a value back to the saved one removes it from the unsaved list;
    /// - Save writes with WritePrivateProfileString and is refused while the macro runs (settings are never changed mid-run);
    /// - after a save the engine is restarted if it was open, so it reads the new values.
    /// Files: Main = engine\settings\wh_config.ini, Manual = manual_planters.ini, WalkBack = walkback_stats.ini, Launcher = launcher.ini.
    /// </summary>
    public sealed class SettingsStore : ObservableObject {
        /// <summary>The store the views bind to (Setting markup extension).</summary>
        public static SettingsStore Current { get; set; }

        readonly Dictionary<string, IniFile> _files = new Dictionary<string, IniFile>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> _order = new List<string>();
        readonly Dictionary<string, string> _pending = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Setting> _settings = new Dictionary<string, Setting>(StringComparer.OrdinalIgnoreCase);
        DateTime _lastMainWrite;

        /// <summary>True while the macro runs or is paused (from the engine log). Save refuses then.</summary>
        public Func<bool> IsLocked { get; set; } = () => false;
        /// <summary>True when the engine is open; it is restarted after a save.</summary>
        public Func<bool> EngineOpen { get; set; } = () => false;
        public Action RestartEngine { get; set; } = () => { };

        public SettingsStore(string main, string manual, string walkBack, string launcher) {
            _files["Main"] = new IniFile(main);
            _files["Manual"] = new IniFile(manual);
            _files["WalkBack"] = new IniFile(walkBack);
            _files["Launcher"] = new IniFile(launcher);
            _lastMainWrite = WriteTime(main);
        }

        public static SettingsStore ForInstall() => new SettingsStore(
            Paths.Config, Path.Combine(Paths.Engine, @"settings\manual_planters.ini"),
            Path.Combine(Paths.Engine, @"settings\walkback_stats.ini"), Path.Combine(Paths.Root, "launcher.ini"));

        public string PathOf(string file) => _files[file].FilePath;

        // ------------------------------------------------------------ defaults (Import-MacroDefaults)
        static readonly Regex MapRx = new Regex(@"(?:config|ManualPlanters)\[""([\w ]+)""\]\s*:=\s*Map\(([^)]*)\)", RegexOptions.Compiled);
        static readonly Regex PairRx = new Regex(@"""(\w+)""\s*,\s*(""([^""]*)""|-?\d*\.?\d+)", RegexOptions.Compiled);

        /// <summary>Reads the engine's built-in defaults from waggle_engine.ahk, so missing keys show the right value.</summary>
        public int LoadDefaults(string engineScript) {
            _defaults.Clear();
            if (!File.Exists(engineScript)) return 0;
            var src = File.ReadAllText(engineScript);
            foreach (Match m in MapRx.Matches(src)) {
                var sec = m.Groups[1].Value;
                foreach (Match kv in PairRx.Matches(m.Groups[2].Value))
                    _defaults[sec + "|" + kv.Groups[1].Value] = kv.Groups[3].Success ? kv.Groups[3].Value : kv.Groups[2].Value;
            }
            _defaults["Settings|WalkBackFromTasks"] = "1";   // Waggle's own key, read by the engine with default 1
            return _defaults.Count;
        }

        /// <summary>Every "section|key" the engine has a default for.</summary>
        public IEnumerable<string> DefaultIds => _defaults.Keys;
        public string Default(string section, string key) => _defaults.TryGetValue(section + "|" + key, out var d) ? d : null;

        // ------------------------------------------------------------ read / change
        static string Id(string file, string section, string key) => file + "|" + section + "|" + key;

        /// <summary>The value saved in the file, or the engine's default when the key is missing.</summary>
        public string Saved(string section, string key, string file = "Main") {
            var v = _files[file].Read(section, key);
            return v == IniFile.Missing ? (Default(section, key) ?? "") : v;
        }

        public string Get(string section, string key, string file = "Main") =>
            _pending.TryGetValue(Id(file, section, key), out var p) ? p : Saved(section, key, file);

        public double GetNumber(string section, string key, double def = 0, string file = "Main") =>
            double.TryParse(Get(section, key, file), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

        public void Set(string section, string key, string value, string file = "Main") {
            value = value ?? "";
            var id = Id(file, section, key);
            if (value == Saved(section, key, file)) { if (_pending.Remove(id)) _order.Remove(id); }
            else { if (!_pending.ContainsKey(id)) _order.Add(id); _pending[id] = value; }
            if (_settings.TryGetValue(id, out var s)) s.Refresh();
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(HasPending));
        }

        public bool IsPending(string section, string key, string file = "Main") => _pending.ContainsKey(Id(file, section, key));
        public int PendingCount => _pending.Count;
        public bool HasPending => _pending.Count > 0;
        public IReadOnlyList<string> PendingIds => _order;

        /// <summary>One shared object per setting: every control bound to it shows the same value.</summary>
        public Setting For(string section, string key, string file = "Main") {
            var id = Id(file, section, key);
            if (!_settings.TryGetValue(id, out var s)) _settings[id] = s = new Setting(this, file, section, key);
            return s;
        }

        // ------------------------------------------------------------ save / discard / sync
        /// <summary>Writes every unsaved change. Returns false (and why) when the macro is running.</summary>
        public bool Save(out string message) {
            if (_pending.Count == 0) { message = ""; return true; }
            if (IsLocked()) { message = "Stop the macro first: settings are never changed while it runs."; return false; }
            bool wasOpen = EngineOpen();
            foreach (var id in _order) {
                var parts = id.Split(new[] { '|' }, 3);
                _files[parts[0]].Write(parts[1], parts[2], _pending[id]);
            }
            int n = _pending.Count;
            _pending.Clear(); _order.Clear();
            _lastMainWrite = WriteTime(PathOf("Main"));
            RefreshAll();
            if (wasOpen) { RestartEngine(); message = $"Saved {n} change{(n == 1 ? "" : "s")}. The engine was restarted so it uses them."; }
            else message = $"Saved {n} change{(n == 1 ? "" : "s")}.";
            return true;
        }

        /// <summary>
        /// Writes one value now, outside the unsaved list (Discord connect, hub options): refused while the macro runs.
        /// An unsaved change of the same key is dropped. Does not restart the engine (the caller decides).
        /// </summary>
        public bool WriteNow(string section, string key, string value, string file, out string message) {
            if (file == "Main" && IsLocked()) { message = "Stop the macro first: settings are never changed while it runs."; return false; }
            var id = Id(file, section, key);
            if (_pending.Remove(id)) _order.Remove(id);
            _files[file].Write(section, key, value ?? "");
            if (file == "Main") _lastMainWrite = WriteTime(PathOf("Main"));
            if (_settings.TryGetValue(id, out var s)) s.Refresh();
            OnPropertyChanged(nameof(PendingCount)); OnPropertyChanged(nameof(HasPending));
            message = "";
            return true;
        }

        public void Discard() { _pending.Clear(); _order.Clear(); RefreshAll(); }

        /// <summary>The engine writes wh_config.ini itself (stats, its own changes): show them when nothing is unsaved here.</summary>
        public bool SyncFromDisk() {
            var t = WriteTime(PathOf("Main"));
            if (t == _lastMainWrite) return false;
            _lastMainWrite = t;
            if (_pending.Count == 0) RefreshAll(); else RefreshSaved();
            return true;
        }

        void RefreshAll() {
            foreach (var s in _settings.Values) s.Refresh();
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(HasPending));
        }
        void RefreshSaved() { foreach (var s in _settings.Values) if (!_pending.ContainsKey(s.Id)) s.Refresh(); }

        static DateTime WriteTime(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
    }

    /// <summary>One setting, for binding: reading gives the current value, writing records an unsaved change.</summary>
    public sealed class Setting : ObservableObject {
        readonly SettingsStore _store;
        public string File { get; }
        public string Section { get; }
        public string Key { get; }
        public string Id => File + "|" + Section + "|" + Key;
        internal Setting(SettingsStore store, string file, string section, string key) { _store = store; File = file; Section = section; Key = key; }

        public string Value {
            get => _store.Get(Section, Key, File);
            set { if (value != Value) _store.Set(Section, Key, value, File); }
        }
        public bool IsPending => _store.IsPending(Section, Key, File);
        internal void Refresh() { OnPropertyChanged(nameof(Value)); OnPropertyChanged(nameof(IsPending)); }
    }
}
