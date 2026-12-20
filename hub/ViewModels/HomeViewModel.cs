// Home page: status, session numbers, quick settings, live view, chart and activity. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class HomeViewModel : ObservableObject {
        readonly SettingsStore _config;
        List<Check> _checks = new List<Check>();
        bool _screenOk, _busy;
        DateTime _lastChecks = DateTime.MinValue, _lastShot = DateTime.MinValue, _logStamp = DateTime.MinValue;
        string _filter = "All";

        public HomeViewModel(SettingsStore config) {
            _config = config;
            EngineChip = new Badge(); RobloxChip = new Badge(); ScreenChip = new Badge(); ReadyChip = new Badge();
            LiveBadge = new Badge(); AutoStop = new Badge();
            Checks = new ObservableCollection<CheckItem>();
            Activity = new ObservableCollection<ActivityItem>();
            RecheckCommand = new RelayCommand(() => RunChecks(true));
            ToggleActivityCommand = new RelayCommand(_ => ActivityAll = !ActivityAll);
            FilterCommand = new RelayCommand(p => { _filter = (string)p; _logStamp = DateTime.MinValue; OnPropertyChanged("Filter"); });
            BringRobloxCommand = new RelayCommand(() => { var r = RobloxWindow.Find(); if (r != null) { Native.ShowWindow(r.Hwnd, 9); Native.SetForegroundWindow(r.Hwnd); } });
        }

        // ---------------------------------------------------------------- bindable state
        string _title = "Engine off", _kind = "muted", _task = "", _field = "—", _pattern = "—", _left = "—", _hive = "—", _runtime = "—";
        string _liveText = "Waiting for the game picture", _liveNote = "";
        double _leftValue; bool _leftVisible, _active, _hasLive, _unverified, _robloxOpen;
        ImageSource _live;

        public string StateTitle { get { return _title; } private set { Set(ref _title, value); } }
        /// <summary>running / paused / ready / notready / error / off (picks the dot colour)</summary>
        public string StateKind { get { return _kind; } private set { Set(ref _kind, value); } }
        public string TaskText { get { return _task; } private set { Set(ref _task, value); } }
        public bool IsActive { get { return _active; } private set { Set(ref _active, value); } }
        public Badge EngineChip { get; private set; }
        public Badge RobloxChip { get; private set; }
        public Badge ScreenChip { get; private set; }
        public Badge ReadyChip { get; private set; }
        public Badge AutoStop { get; private set; }
        public QuickSettingsViewModel Quick { get; set; }
        public SetupViewModel Setup { get; set; }
        // the strip of smaller session numbers
        public string RuntimeTip { get; private set; } = "Not started this session";
        public string RuntimeLabel { get; private set; } = "Runtime";
        public string SessionLabel { get; private set; } = "This session";
        /// <summary>Activity shows the newest 12 lines until "Show more" (then up to 50).</summary>
        public bool ActivityAll { get => _actAll; set { if (Set(ref _actAll, value)) { _logStamp = DateTime.MinValue; OnPropertyChanged(nameof(ActivityMoreText)); } } }
        bool _actAll;
        public string ActivityMoreText => _actAll ? "Show less" : "Show more";
        public bool ActivityHasMore { get; private set; }
        public string StatGather { get; private set; } = "0:00:00";
        public string StatConvert { get; private set; } = "0:00:00";
        public string StatQuests { get; private set; } = "0";
        public string StatKills { get; private set; } = "0 / 0";
        public string StatPlanters { get; private set; } = "0";
        public string StatDisconnects { get; private set; } = "0";
        public HoneyChartViewModel Honey { get; set; }
        public string Field { get { return _field; } private set { Set(ref _field, value); } }
        public string Pattern { get { return _pattern; } private set { Set(ref _pattern, value); } }
        public string TimeLeft { get { return _left; } private set { Set(ref _left, value); } }
        public double TimeLeftUsed { get { return _leftValue; } private set { Set(ref _leftValue, value); } }
        public bool TimeLeftVisible { get { return _leftVisible; } private set { Set(ref _leftVisible, value); } }
        public string Hive { get { return _hive; } private set { Set(ref _hive, value); } }
        public string Runtime { get { return _runtime; } private set { Set(ref _runtime, value); } }

        public ImageSource LiveImage { get { return _live; } private set { Set(ref _live, value); } }
        public bool HasLive { get { return _hasLive; } private set { Set(ref _hasLive, value); } }
        public bool LiveUnverified { get { return _unverified; } private set { Set(ref _unverified, value); } }
        public string LiveText { get { return _liveText; } private set { Set(ref _liveText, value); } }
        public string LiveNote { get { return _liveNote; } private set { Set(ref _liveNote, value); } }
        public Badge LiveBadge { get; private set; }
        public bool RobloxOpen { get { return _robloxOpen; } private set { Set(ref _robloxOpen, value); } }

        public ObservableCollection<CheckItem> Checks { get; private set; }
        public ObservableCollection<ActivityItem> Activity { get; private set; }
        public string Filter { get { return _filter; } }

        public ICommand RecheckCommand { get; private set; }
        public ICommand FilterCommand { get; private set; }
        public ICommand ToggleActivityCommand { get; private set; }
        public ICommand BringRobloxCommand { get; private set; }

        /// <summary>Blocking problems (everything that failed except "covered", which Start fixes by itself).</summary>
        public List<Check> Blocking { get { return _checks.Where(c => c.State == "fail" && c.Name != "Nothing covering the game").ToList(); } }
        public bool ChecksFresh { get { return _checks.Count > 0 && (DateTime.Now - _lastChecks).TotalSeconds < 60; } }

        // ---------------------------------------------------------------- refresh (called every second by the shell)
        public void Refresh(MacroState st, EngineLog log, double runtime) {
            var rb = RobloxWindow.Find();
            bool rbMin = rb != null && Native.IsIconic(rb.Hwnd);
            RobloxOpen = rb != null;
            if ((DateTime.Now - _lastChecks).TotalSeconds >= 5) RunChecks(false);

            var blocking = Blocking;
            bool notReady = st.State == "Stopped" && blocking.Count > 0;
            StateKind = st.State == "Running" ? "running" : st.State == "Paused" ? "paused" : st.State == "Stopped" ? (notReady ? "notready" : "ready") : st.State == "Error" ? "error" : "off";
            StateTitle = st.State == "Not open" ? "Engine off" : st.State == "Stopped" ? (notReady ? "Not ready" : "Ready to start") : st.State == "Error" ? "Stopped by a problem" : st.State;

            bool verified = rb != null && !rbMin && _screenOk;
            if (st.Open) EngineChip.Show("Engine connected", "ok"); else EngineChip.Show("Engine off", "muted");
            if (rb == null) RobloxChip.Show("Roblox not open", "err"); else if (rbMin) RobloxChip.Show("Roblox minimised", "warn"); else RobloxChip.Show("Roblox open", "ok");
            var screen = _checks.FirstOrDefault(c => c.Name == "Screen readable");
            if (rb == null || rbMin) ScreenChip.Show("Game screen: not visible", "muted");
            else if (screen == null) ScreenChip.Show("Game screen: checking", "muted");
            else if (verified) ScreenChip.Show("Bee Swarm screen verified", "ok");
            else ScreenChip.Show("Game screen not verified", "warn");
            if (st.State == "Running" || st.State == "Paused") ReadyChip.Show("Macro " + st.State.ToLowerInvariant(), st.State == "Running" ? "ok" : "warn");
            else if (_checks.Count == 0) ReadyChip.Show("Checks not run yet", "muted");
            else if (blocking.Count > 0) ReadyChip.Show(blocking.Count + " check" + (blocking.Count != 1 ? "s" : "") + " failed", "err");
            else ReadyChip.Show("All checks passed", "ok");

            IsActive = st.State == "Running" || st.State == "Paused";
            if (st.State == "Not open") TaskText = "The engine is not running. Start (F1) opens it and begins.";
            else if (st.State == "Stopped") TaskText = notReady
                ? "Not ready to start: " + string.Join(", ", blocking.Select(b => b.Name.ToLowerInvariant())) + " failed. See the pre-flight check below."
                : "The macro is idle. Press Start or " + _config.Get("Settings", "StartHotkey") + " to begin.";
            else if (st.State == "Error") TaskText = st.Error;
            else TaskText = string.IsNullOrEmpty(st.Task) ? "Working..." : st.Task;

            var field = !string.IsNullOrEmpty(st.Field) ? st.Field : _config.Get("Gather", "FieldName1");
            var pattern = !string.IsNullOrEmpty(st.Pattern) ? st.Pattern : _config.Get("Gather", "FieldPattern1");
            Field = string.IsNullOrEmpty(field) ? "—" : field;
            Pattern = string.IsNullOrEmpty(pattern) ? "—" : pattern;
            TimeSpan? left = st.LimitEnd.HasValue ? st.LimitEnd.Value - DateTime.Now : (TimeSpan?)null;
            bool hasLeft = left.HasValue && left.Value.TotalSeconds > 0;
            TimeLeft = hasLeft ? string.Format("{0}:{1:00}", (int)Math.Floor(left.Value.TotalMinutes), left.Value.Seconds) : "—";
            double limit = 0;
            if (hasLeft && !string.IsNullOrEmpty(st.Field))
                for (int n = 1; n <= 3; n++) if (_config.Get("Gather", "FieldName" + n) == st.Field) { limit = _config.GetNumber("Gather", "FieldUntilMins" + n, 0); break; }
            TimeLeftVisible = limit > 0;
            if (limit > 0) TimeLeftUsed = 1.0 - Math.Min(1.0, left.Value.TotalMinutes / limit);
            Hive = "Slot " + _config.Get("Settings", "HiveSlot");
            Runtime = runtime > 0 ? FormatDuration(runtime) : "—";
            // the engine keeps the last session's numbers after a stop: say so, so they are never read as live
            bool live = st.State == "Running" || st.State == "Paused";
            RuntimeLabel = live || runtime <= 0 ? "Runtime" : "Last session ran";
            SessionLabel = live ? "This session" : runtime > 0 ? "Last session (the macro is stopped)" : "This session";
            RuntimeTip = live ? "Time since the macro was started" : runtime > 0 ? "How long the last session ran. It starts again from 0 when you press Start." : "Not started this session";
            double G(string k) => _config.GetNumber("Status", k, 0);
            StatGather = FormatDuration(G("SessionGatherTime")); StatConvert = FormatDuration(G("SessionConvertTime"));
            StatQuests = G("SessionQuestsComplete").ToString("0"); StatKills = $"{G("SessionBugKills"):0} / {G("SessionBossKills") + G("SessionViciousKills"):0}";
            StatPlanters = G("SessionPlantersCollected").ToString("0"); StatDisconnects = G("SessionDisconnects").ToString("0");
            foreach (var n in new[] { nameof(RuntimeTip), nameof(RuntimeLabel), nameof(SessionLabel), nameof(StatGather), nameof(StatConvert), nameof(StatQuests), nameof(StatKills), nameof(StatPlanters), nameof(StatDisconnects) }) OnPropertyChanged(n);

            UpdateLive(rb, rbMin, verified, screen != null);
            UpdateActivity(log);
        }

        public static string FormatDuration(double sec) {
            if (sec <= 0) return "0:00:00";
            var t = TimeSpan.FromSeconds(Math.Floor(sec));
            return string.Format("{0}:{1:00}:{2:00}", (int)Math.Floor(t.TotalHours), t.Minutes, t.Seconds);
        }

        // ---------------------------------------------------------------- pre-flight (off the UI thread)
        async void RunChecks(bool force) {
            if (_busy || (!force && (DateTime.Now - _lastChecks).TotalSeconds < 5)) return;
            _busy = true; _lastChecks = DateTime.Now;
            bool ok = false;
            var res = await Task.Run(() => Preflight.Run(_config, out ok));
            _checks = res; _screenOk = ok; _busy = false;
            Checks.Clear();
            foreach (var c in res) {
                bool soft = c.State == "fail" && c.Name == "Nothing covering the game";
                var tip = string.Join("\n\n", new[] { c.Detail, string.IsNullOrEmpty(c.Fix) ? null : "Fix: " + c.Fix }.Where(s => !string.IsNullOrEmpty(s)));
                Checks.Add(new CheckItem {
                    Name = c.Name, Kind = soft ? "soft" : c.State, Detail = c.Detail, Fix = c.Fix, ToolTip = tip,
                    Note = soft ? "Start brings Roblox to the front." : c.State == "info" ? "Check it yourself (hover for how)." : ""
                });
            }
        }

        // ---------------------------------------------------------------- live game view (every 2 s, off the UI thread)
        async void UpdateLive(RobloxWindow rb, bool rbMin, bool verified, bool screenChecked) {
            if (rb == null) { LiveImage = null; LiveText = "Roblox is not open."; }
            else if (rbMin) { LiveImage = null; LiveText = "Roblox is minimised."; }
            else if ((DateTime.Now - _lastShot).TotalSeconds >= 2) {
                _lastShot = DateTime.Now;
                var hwnd = rb.Hwnd;
                var img = await Task.Run(() => Capture(hwnd, 720));
                if (img != null) LiveImage = img;
            }
            HasLive = LiveImage != null;
            LiveUnverified = HasLive && rb != null && !verified;
            LiveNote = !LiveUnverified ? "" : screenChecked ? "Not confirmed as Bee Swarm: the Honey/Pollen bar is not visible (another game, a menu, or still loading)." : "Checking the game screen...";
            if (!HasLive) LiveBadge.Show("OFF", "muted"); else if (LiveUnverified) LiveBadge.Show("UNVERIFIED", "warn"); else LiveBadge.Show("LIVE", "ok");
        }

        // Only the Roblox window itself is captured, never the desktop or other programs.
        static BitmapSource Capture(IntPtr hwnd, int maxWidth) {
            if (Native.IsHungAppWindow(hwnd)) return null;
            using (var bmp = Native.CaptureWindow(hwnd)) {
                if (bmp == null) return null;
                int w = Math.Min(maxWidth, bmp.Width), h = Math.Max(1, bmp.Height * w / bmp.Width);
                using (var small = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                    using (var g = Graphics.FromImage(small)) {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                        g.DrawImage(bmp, 0, 0, w, h);
                    }
                    var data = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    try {
                        var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, data.Scan0, data.Stride * h, data.Stride);
                        src.Freeze();
                        return src;
                    } finally { small.UnlockBits(data); }
                }
            }
        }

        // ---------------------------------------------------------------- activity (Get-ActivityEntries, newest first)
        void UpdateActivity(EngineLog log) {
            var entries = log.Entries();
            if (!log.Changed && _logStamp != DateTime.MinValue) return;
            _logStamp = DateTime.Now;
            var outList = new List<ActivityItem>();
            string why = null;
            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                if (e.State == "Reason" && i + 1 < entries.Count) {
                    var nx = entries[i + 1];
                    if (nx.State != "Reason" && e.Time.HasValue && nx.Time.HasValue && (nx.Time.Value - e.Time.Value).TotalSeconds <= 5) { why = e.Objective.Trim(); continue; }
                }
                var last = outList.Count > 0 ? outList[outList.Count - 1] : null;
                if (last != null && last.Text == e.Text && why == null) { last.Repeats++; continue; }
                outList.Add(new ActivityItem { Stamp = e.Time, Time = e.Time.HasValue ? e.Time.Value.ToString("HH:mm:ss") : "", Text = e.Text, Kind = EngineLog.Kind(e), Repeats = 1 });
                why = null;
            }
            Activity.Clear();
            int shown = 0;
            int max = _actAll ? 50 : 12, total = 0;
            for (int i = outList.Count - 1; i >= 0; i--) {
                if (_filter == "Problems" && outList[i].Kind != "error" && outList[i].Kind != "warn") continue;
                total++;
                if (shown < max) { Activity.Add(outList[i]); shown++; }
            }
            ActivityHasMore = total > 12; OnPropertyChanged(nameof(ActivityHasMore));
        }

        public void SetAutoStop(string hours) {
            AutoStop.Show(!string.IsNullOrEmpty(hours) && hours != "0" ? "Auto-stop after " + hours + " h" : "Auto-stop off", "muted");
        }
    }
}
