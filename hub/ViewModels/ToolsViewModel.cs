// Tools page: running unattended, the phone page, recovery and the Path Recorder.
// Its preferences are the hub's own (launcher.ini), saved at once; the page stays usable while the macro runs. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class ToolsViewModel : ObservableObject, IRefreshPage {
        readonly PageContext _ctx;
        readonly SettingsStore _s;
        readonly RemoteServer _remote;
        readonly Action _restartEngine;
        readonly Func<string, string, int, Process> _runTool;

        /// <param name="runTool">Starts an engine tool script (the self-test passes a fake).</param>
        public ToolsViewModel(PageContext ctx, RemoteServer remote, Action restartEngine, Func<string, string, int, Process> runTool = null) {
            _ctx = ctx; _s = ctx.Store; _remote = remote; _restartEngine = restartEngine;
            _runTool = runTool ?? ((script, args, _) => Process.Start(new ProcessStartInfo(Paths.EngineExe, "\"" + script + "\"" + args) { WorkingDirectory = Paths.Engine, UseShellExecute = false }));
            RestartCommand = new RelayCommand(() => { _restartEngine(); _ctx.Toast("Restarting the engine...", "info"); }, () => !_ctx.Locked);
            FrontCommand = new RelayCommand(() => { var r = RobloxWindow.Find(); if (r != null) { Native.ShowWindow(r.Hwnd, 9); Native.SetForegroundWindow(r.Hwnd); } else _ctx.Toast("Roblox is not open.", "info"); });
            LogCommand = new RelayCommand(() => { if (File.Exists(Paths.DebugLog)) Process.Start("notepad.exe", "\"" + Paths.DebugLog + "\"")?.Dispose(); else _ctx.Toast("There is no engine log yet.", "info"); });
            FolderCommand = new RelayCommand(() => Process.Start("explorer.exe", "\"" + Path.Combine(Paths.Engine, "settings") + "\"")?.Dispose());
            NewPinCommand = new RelayCommand(() => { _s.WriteNow("Launcher", "RemotePin", "", "Launcher", out _); _remote.Settings(); UpdateRemote(); _ctx.Toast("New PIN made. Phones using the old one must enter the new one.", "ok"); });
            PictureCheckCommand = new RelayCommand(async () => await PictureCheck(), () => !_checking);
            CalibrateCommand = new RelayCommand(async () => await Calibrate(), () => !_checking);
            RecorderCommand = new RelayCommand(() => {
                var pr = Path.Combine(Paths.Engine, @"tools\PathRecorder.ahk");
                if (File.Exists(pr)) _runTool(pr, "", 0)?.Dispose(); else _ctx.Toast("PathRecorder.ahk was not found in the engine.", "error");
            });
            Routes = RouteList(Paths.Engine);
            _route = Routes.Count > 0 ? Routes.FirstOrDefault(r => r.Value == "wf-pinetree")?.Value ?? Routes[0].Value : "";
            _fromHive = !IsWalkHome(_route);
            TestPathCommand = new RelayCommand(TestPath, () => _testTimer == null);
            _s.For("Launcher", "StopAfterHours", "Launcher").PropertyChanged += (o, e) => OnPropertyChanged(nameof(StopAfter));
            UpdateRemote();
        }

        public void Refresh() { OnPropertyChanged(nameof(StartWithWindows)); UpdateRemote(); CommandManager.InvalidateRequerySuggested(); }

        // ---------------------------------------------------------------- preferences (launcher.ini, saved at once)
        bool Pref(string key, string def) { var v = _s.Get("Launcher", key, "Launcher"); return (string.IsNullOrEmpty(v) ? def : v) == "1"; }
        void SetPref(string key, bool on) => _s.WriteNow("Launcher", key, on ? "1" : "0", "Launcher", out _);

        public bool StartWithWindows {
            get => StartupShortcut.Exists;
            set {
                SetPref("StartWithWindows", value);
                try { StartupShortcut.Set(value); _ctx.Toast(value ? "Waggle Hub will open when you sign in to Windows." : "Waggle Hub will no longer open with Windows.", "ok"); }
                catch (Exception ex) { _ctx.Toast("Could not change the Startup shortcut: " + ex.Message, "error"); }
                OnPropertyChanged();
            }
        }
        public bool AutoStartMacro { get => Pref("AutoStartMacro", "0"); set { SetPref("AutoStartMacro", value); OnPropertyChanged(); } }
        public bool Watchdog { get => Pref("Watchdog", "1"); set { SetPref("Watchdog", value); OnPropertyChanged(); } }
        public bool GameWatchdog { get => Pref("GameWatchdog", "1"); set { SetPref("GameWatchdog", value); OnPropertyChanged(); } }
        public string StopAfter {
            get { var v = _s.Get("Launcher", "StopAfterHours", "Launcher"); return string.IsNullOrEmpty(v) ? "0" : v; }
            set { if (value != null && value != StopAfter) { _s.WriteNow("Launcher", "StopAfterHours", value, "Launcher", out _); AutoStopChanged?.Invoke(); } }
        }
        public event Action AutoStopChanged;

        // ---------------------------------------------------------------- phone page
        public bool RemoteOn {
            get => Pref("RemoteOn", "0");
            set {
                SetPref("RemoteOn", value);
                if (value) { if (_remote.Start()) _ctx.Toast("Phone page on. Windows may ask once whether to allow it on private networks: allow it there.", "ok"); else _ctx.Toast(_remote.LastError, "error"); }
                else { _remote.Stop(); _ctx.Toast("Phone page off.", "info"); }
                OnPropertyChanged(); UpdateRemote();
            }
        }
        string _addr = "", _pin = "";
        public string RemoteAddress { get => _addr; private set => Set(ref _addr, value); }
        public string RemotePin { get => _pin; private set => Set(ref _pin, value); }

        void UpdateRemote() {
            var cfg = _remote.Settings();
            RemotePin = cfg.Pin;
            var a = RemoteServer.Addresses();
            RemoteAddress = !cfg.On ? "Turn the phone page on first." : _remote.LastError != "" ? _remote.LastError
                : a.Count > 0 ? string.Join("\n", a.ConvertAll(x => $"http://{x}:{cfg.Port}")) : "No network address found.";
        }

        // ---------------------------------------------------------------- path tester
        public sealed class RouteItem { public string Value { get; set; } public string Label { get; set; } }
        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string> {
            ["gtf"] = "go to field", ["gtp"] = "go to planter", ["gtc"] = "go to", ["gtb"] = "go to booster", ["gtq"] = "go to quest giver", ["wf"] = "walk home from", ["wb"] = "walk back from" };

        /// <summary>Every route file in navigation\paths, as "wf-pinetree  ·  walk home from pinetree".</summary>
        public static List<RouteItem> RouteList(string engineDir) {
            var dir = System.IO.Path.Combine(engineDir, @"navigation\paths");
            if (!System.IO.Directory.Exists(dir)) return new List<RouteItem>();
            return System.IO.Directory.GetFiles(dir, "*.ahk").Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .Select(n => { var i = n.IndexOf('-'); var k = i > 0 ? n.Substring(0, i) : ""; return new RouteItem { Value = n, Label = Kinds.TryGetValue(k, out var w) ? $"{n}  ·  {w} {n.Substring(i + 1)}" : n }; }).ToList();
        }
        static bool IsWalkHome(string r) => r != null && (r.StartsWith("wf-") || r.StartsWith("wb-"));

        public List<RouteItem> Routes { get; }
        public string RouteChoices => string.Join("|", Routes.Select(r => r.Label.Replace("|", "/") + "=" + r.Value));
        string _route; bool _fromHive;
        public string Route { get => _route; set { if (Set(ref _route, value)) { FromHive = !IsWalkHome(value); } } }
        /// <summary>Reset to the hive first: right for routes that start at the hive (go to ...); walks home start where you stand.</summary>
        public bool FromHive { get => _fromHive; set => Set(ref _fromHive, value); }
        string _testText = "Plays one route in the game, as the macro would.";
        public string TestText { get => _testText; private set => Set(ref _testText, value); }
        public ICommand TestPathCommand { get; }
        /// <summary>Asks before moving the character (the self-test answers instead).</summary>
        public Func<string, bool> Confirm = text => System.Windows.MessageBox.Show(System.Windows.Application.Current.MainWindow, text, "Waggle Hub", System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Information) == System.Windows.MessageBoxResult.OK;
        public string StatePath = System.IO.Path.Combine(Paths.Engine, @"settings\waggle_state.ini");
        System.Windows.Threading.DispatcherTimer _testTimer;
        DateTime _testStart;

        void TestPath() {
            if (string.IsNullOrEmpty(_route)) return;
            var st = _ctx.State().State;
            if (st != "Stopped") { _ctx.Toast(st == "Not open" ? "The engine is not running. Restart it on this page first." : "Stop the macro first: the path tester moves your character.", "warn"); return; }
            if (!_ctx.RobloxOpen()) { _ctx.Toast("Open Roblox first.", "warn"); return; }
            if (!Confirm($"This moves your character in the game:\n\n{_route}" + (_fromHive ? "\n\nIt resets to your hive first, then walks the route." : "\n\nIt starts where your character stands now.") + "\n\nDon't touch the keyboard or mouse until it ends (about a minute at most).")) return;
            var ini = new IniFile(StatePath);
            ini.Write("PathTest", "Route", _route); ini.Write("PathTest", "FromHive", _fromHive ? "1" : "0"); ini.Write("PathTest", "Result", "");
            if (!_ctx.Send(EngineCommand.TestPath)) { _ctx.Toast("The engine did not answer. It may still be loading.", "warn"); return; }
            TestText = "Walking " + _route + "...";
            _testStart = DateTime.Now;
            _testTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _testTimer.Tick += (o, e) => PollTest();
            _testTimer.Start();
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>Reads [PathTest] Result: "running|time", "done|seconds|at hive 1/0/-|time" or "fail:why|time".</summary>
        public static string ResultText(string route, string result) {
            if (string.IsNullOrEmpty(result) || result.StartsWith("running")) return null;
            var p = result.Split('|');
            if (p[0].StartsWith("fail:")) return "Not tested: " + p[0].Substring(5) + ".";
            if (p[0] == "done" && p.Length >= 3) return $"{route} took {p[1]} s" + (p[2] == "1" ? ", and ended at your hive." : p[2] == "0" ? ", and did NOT end at your hive." : ".");
            return null;
        }

        void PollTest() {
            var r = ResultText(_route, new IniFile(StatePath).Get("PathTest", "Result"));
            if (r == null && (DateTime.Now - _testStart).TotalSeconds < 150) return;
            _testTimer.Stop(); _testTimer = null; CommandManager.InvalidateRequerySuggested();
            TestText = r ?? "No answer from the engine within 150 s.";
            _ctx.Toast(TestText, r != null && r.Contains("NOT") || r == null || r.StartsWith("Not") ? "warn" : "ok");
        }

        // ---------------------------------------------------------------- recovery
        public ICommand RestartCommand { get; }
        public ICommand FrontCommand { get; }
        public ICommand LogCommand { get; }
        public ICommand FolderCommand { get; }
        public ICommand NewPinCommand { get; }
        public ICommand PictureCheckCommand { get; }
        public ICommand CalibrateCommand { get; }
        public ICommand RecorderCommand { get; }
        bool _checking;
        void Busy(bool on) { _checking = on; CommandManager.InvalidateRequerySuggested(); }

        /// <summary>Finds engine pictures that no longer match the game. Only reads the screen; sends no keys.</summary>
        async Task PictureCheck() {
            if (!_ctx.RobloxOpen()) { _ctx.Toast("Open Roblox first: the check reads the game window.", "warn"); return; }
            _ctx.Toast("Checking every engine picture against the game (about a minute)...", "info");
            Busy(true);
            try {
                using (var p = _runTool(Path.Combine(Paths.Engine, @"tools\PictureCheck.ahk"), "", 0)) await Task.Run(() => p?.WaitForExit());
                var rep = Path.Combine(Paths.Engine, @"settings\picturecheck\report.txt");
                if (File.Exists(rep)) { Process.Start("notepad.exe", "\"" + rep + "\"")?.Dispose(); _ctx.Toast("Picture check done.", "ok"); }
                else _ctx.Toast("The picture check did not finish. See settings\\picturecheck\\error.txt.", "error");
            } finally { Busy(false); }
        }

        /// <summary>Re-takes key pictures (like the Pollen label) from the player's own game. Stand at the hive first.</summary>
        async Task Calibrate() {
            if (!_ctx.RobloxOpen()) { _ctx.Toast("Open Roblox first and stand at your hive.", "warn"); return; }
            var st = _ctx.State().State;
            if (st == "Running" || st == "Paused") { _ctx.Toast("Stop the macro first: calibrating restarts the engine.", "warn"); return; }
            Busy(true);
            try {
                using (var p = _runTool(Path.Combine(Paths.Engine, @"tools\Calibrate.ahk"), "", 0)) await Task.Run(() => p?.WaitForExit(60000));
                var rep = Path.Combine(Paths.Engine, @"settings\picturecheck\calibrate.txt");
                if (!File.Exists(rep)) { _ctx.Toast("Calibration did not finish.", "error"); return; }
                var m = Regex.Match(File.ReadAllText(rep), @"(\d+) picture\(s\) calibrated");
                if (m.Success && int.Parse(m.Groups[1].Value) > 0) {
                    _ctx.Toast($"{m.Groups[1].Value} picture(s) calibrated from your game. Restarting the engine to use them.", "ok");
                    _restartEngine();
                } else { _ctx.Toast("Nothing needed calibrating (or the hive was not on screen). Details opened in Notepad.", "info"); Process.Start("notepad.exe", "\"" + rep + "\"")?.Dispose(); }
            } finally { Busy(false); }
        }
    }
}
