// Movement page. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class TaskRow { public int Index { get; set; } public string Number { get; set; } public string Label { get; set; } public bool CanUp { get; set; } public bool CanDown { get; set; } public bool Moved { get; set; } }
    public sealed class RouteRow { public string Name { get; set; } public string Ok { get; set; } public string Fail { get; set; } public Badge Status { get; set; } public bool SwitchedOff { get; set; } }

    public sealed class MovementViewModel : ObservableObject {
        public static readonly string[] TaskNames = { "Night", "Mondo", "Planter", "Bugrun", "Collect", "QuestRotate", "Boost", "GoGather" };
        static readonly Dictionary<string, string> TaskLabels = new Dictionary<string, string> {
            ["Night"] = "Night (Vicious Bee)", ["Mondo"] = "Mondo Chick", ["Planter"] = "Planters", ["Bugrun"] = "Bug runs",
            ["Collect"] = "Collect (dispensers, machines)", ["QuestRotate"] = "Quests", ["Boost"] = "Boosts", ["GoGather"] = "Go gather" };

        readonly PageContext _ctx;
        readonly SettingsStore _store;
        DispatcherTimer _speedTimer;
        DateTime _since;

        public MovementViewModel(PageContext ctx) {
            _ctx = ctx; _store = ctx.Store;
            MoveCommand = new RelayCommand(p => { var a = (string)p; Move(int.Parse(a.Split(',')[0]), int.Parse(a.Split(',')[1])); });
            RouteOnCommand = new RelayCommand(p => {
                var r = (string)p; _store.WriteNow(r, "streak", "0", "WalkBack", out _);
                DrawRoutes(); _ctx.Toast($"Route {r} turned back on.", "ok");
            });
            ReadSpeedCommand = new RelayCommand(StartSpeedRead, () => _speedTimer == null || !_speedTimer.IsEnabled);
            UseSpeedCommand = new RelayCommand(() => {
                _store.Set("Settings", "MoveSpeedNum", SpeedValue); SpeedUseVisible = false;
                _ctx.Toast($"Movement speed set to {SpeedValue}. Save to keep it.", "ok");
            });
            _store.For("Settings", "priorityListNumeric").PropertyChanged += (s, e) => { if (e.PropertyName == nameof(Setting.Value)) DrawOrder(-1); };
            DrawOrder(-1);
            DrawRoutes();
        }

        // ---------------------------------------------------------------- task priority ("priorityListNumeric": digits 1-8)
        public ObservableCollection<TaskRow> TaskOrder { get; } = new ObservableCollection<TaskRow>();
        public ICommand MoveCommand { get; }

        public static List<string> Order(string digits) {
            var list = new List<string>();
            foreach (var ch in digits ?? "") {
                int i = ch - '1';
                if (i >= 0 && i < TaskNames.Length && !list.Contains(TaskNames[i])) list.Add(TaskNames[i]);
            }
            foreach (var n in TaskNames) if (!list.Contains(n)) list.Add(n);
            return list;
        }

        void DrawOrder(int moved) {
            var order = Order(_store.Get("Settings", "priorityListNumeric"));
            TaskOrder.Clear();
            for (int i = 0; i < order.Count; i++)
                TaskOrder.Add(new TaskRow { Index = i, Number = (i + 1).ToString(), Label = TaskLabels[order[i]], CanUp = i > 0, CanDown = i < order.Count - 1, Moved = i == moved });
        }

        /// <summary>Moves task i one place up (dir -1) or down (dir 1); dir 0 moves it to the top.</summary>
        public void Move(int i, int dir) {
            var order = Order(_store.Get("Settings", "priorityListNumeric"));
            if (i < 0 || i >= order.Count) return;
            int j;
            if (dir == 0) { if (i == 0) return; var top = order[i]; order.RemoveAt(i); order.Insert(0, top); j = 0; }
            else { j = i + dir; if (j < 0 || j >= order.Count) return; var t = order[i]; order[i] = order[j]; order[j] = t; }
            _store.Set("Settings", "priorityListNumeric", string.Concat(order.Select(n => Array.IndexOf(TaskNames, n) + 1)));
            DrawOrder(j);
        }

        // ---------------------------------------------------------------- walk-back routes (navigation\paths\wb-*.ahk, stats in walkback_stats.ini)
        public List<RouteRow> Routes { get; private set; }
        public bool HasRoutes => Routes.Count > 0;
        public ICommand RouteOnCommand { get; }

        void DrawRoutes() {
            var dir = Path.Combine(Paths.Engine, @"navigation\paths");
            var names = Directory.Exists(dir) ? Directory.GetFiles(dir, "wb-*.ahk").Select(f => Path.GetFileNameWithoutExtension(f).Substring(3)).ToList() : new List<string>();
            Routes = names.Select(r => {
                var ok = Def(_store.Get(r, "ok", "WalkBack")); var fail = Def(_store.Get(r, "fail", "WalkBack"));
                int.TryParse(_store.Get(r, "streak", "WalkBack"), out var streak); int.TryParse(ok, out var okN);
                return new RouteRow { Name = r, Ok = ok, Fail = fail, SwitchedOff = streak >= 3,
                    Status = streak >= 3 ? new Badge { Text = "Switched off", Kind = "err" } : okN > 0 ? new Badge { Text = "Working", Kind = "ok" } : new Badge { Text = "Not tested", Kind = "muted" } };
            }).ToList();
            OnPropertyChanged(nameof(Routes)); OnPropertyChanged(nameof(HasRoutes));
        }
        static string Def(string v) => string.IsNullOrEmpty(v) ? "0" : v;

        // ---------------------------------------------------------------- read movement speed from the game
        // Engine command 10 opens Settings in the game, reads Movespeed and writes [Status] WaggleSpeedRead = "<number>|<time>[|buff]" or "fail:<reason>|<time>".
        string _speedText = "", _speedValue = "";
        bool _useVisible;
        public string SpeedText { get => _speedText; private set => Set(ref _speedText, value); }
        public string SpeedValue { get => _speedValue; private set { if (Set(ref _speedValue, value)) OnPropertyChanged(nameof(UseText)); } }
        public string UseText => "Use " + _speedValue;
        public bool SpeedUseVisible { get => _useVisible; private set => Set(ref _useVisible, value); }
        public ICommand ReadSpeedCommand { get; }
        public ICommand UseSpeedCommand { get; }

        void StartSpeedRead() {
            var st = _ctx.State();
            if (st.State != "Stopped") { _ctx.Toast(st.State == "Running" || st.State == "Paused" ? "Stop the macro first: reading the speed opens a menu in the game." : "Start the engine first (it is off).", "warn"); return; }
            if (!_ctx.RobloxOpen()) { _ctx.Toast("Open Roblox first.", "warn"); return; }
            _since = DateTime.Now.AddSeconds(-2);
            if (!_ctx.Send(EngineCommand.ReadSpeed)) { _ctx.Toast("The engine did not answer.", "error"); return; }
            SpeedUseVisible = false; SpeedText = "Reading in the game...";
            if (_speedTimer == null) { _speedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _speedTimer.Tick += (s, e) => PollSpeed(); }
            _speedTimer.Start();
            CommandManager.InvalidateRequerySuggested();
        }

        public sealed class SpeedResult { public bool Ok, Buff; public double Value; public string Text; }
        static readonly Regex SpeedLine = new Regex(@"^(.*?)\|(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)(\|buff)?$");

        /// <summary>Parses "30|2026-12-16 18:00:00[|buff]" or "fail:reason|time"; null if older than since.</summary>
        public static SpeedResult ParseSpeed(string raw, DateTime since) {
            var m = SpeedLine.Match(raw ?? "");
            if (!m.Success) return null;
            var t = DateTime.ParseExact(m.Groups[2].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (t < since) return null;
            var v = m.Groups[1].Value;
            if (v.StartsWith("fail:")) return new SpeedResult { Ok = false, Text = v.Substring(5) };
            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return new SpeedResult { Ok = true, Value = n, Buff = m.Groups[3].Success };
            return new SpeedResult { Ok = false, Text = $"unreadable answer '{v}'" };
        }

        void PollSpeed() {
            var r = ParseSpeed(_store.Saved("Status", "WaggleSpeedRead"), _since);
            bool timedOut = (DateTime.Now - _since).TotalSeconds > 45;
            if (r == null && !timedOut) return;
            _speedTimer.Stop(); CommandManager.InvalidateRequerySuggested();
            if (r == null) { SpeedText = "No answer from the engine."; return; }
            if (!r.Ok) { SpeedText = $"Could not read it: {r.Text}."; return; }
            var v = r.Value.ToString(CultureInfo.InvariantCulture);
            if (r.Buff) { SpeedText = $"Game says {v}, but a speed buff (Haste) looks active, so this is too high. Read again when it wears off."; return; }
            var cur = _store.GetNumber("Settings", "MoveSpeedNum", 0);
            if (cur == r.Value) SpeedText = $"Game says {v}: matches.";
            else { SpeedText = $"Game says {v} (set: {cur.ToString(CultureInfo.InvariantCulture)})."; SpeedValue = v; SpeedUseVisible = true; }
        }
    }
}
