// Home's "Honey earned" card. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class HoneyBar { public string Label; public double Value; public string Tip; public bool Future; }
    public sealed class ChartMode : ObservableObject {
        bool _enabled = true, _on;
        public string Key { get; set; } public string Label { get; set; }
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
        public bool On { get => _on; set => Set(ref _on, value); }
        public string Tip => _enabled ? null : "Needs at least 3 honey readings in this range (one every 5 minutes while the macro runs).";
        public void Changed() => OnPropertyChanged(nameof(Tip));
    }

    public sealed class HoneyChartViewModel : ObservableObject {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        string _stamp;
        HoneyEarned _earned;
        bool _picked;
        string _mode = "Days";
        readonly Func<string> _state;
        readonly string _path;

        public HoneyChartViewModel(Func<string> macroState, string historyPath = null) {
            _state = macroState; _path = historyPath ?? HoneyStats.HistoryPath;
            Modes = new List<ChartMode> { new ChartMode { Key = "15m", Label = "15 min" }, new ChartMode { Key = "1h", Label = "Hour" }, new ChartMode { Key = "Session", Label = "Session" },
                new ChartMode { Key = "Hours", Label = "Today" }, new ChartMode { Key = "Days", Label = "14 days" } };
            PickCommand = new RelayCommand(p => { _mode = (string)p; _picked = true; Update(false); });
        }

        public List<ChartMode> Modes { get; }
        public ICommand PickCommand { get; }
        public string Mode => _mode;
        public bool IsLine => _mode == "15m" || _mode == "1h" || _mode == "Session";
        public List<HoneyPoint> Points { get; private set; } = new List<HoneyPoint>();
        public List<HoneyBar> Bars { get; private set; } = new List<HoneyBar>();
        public string Empty { get; private set; } = "";
        public bool HasEmpty => Empty != "";
        public string Summary { get; private set; } = "";
        public event Action Redraw;

        /// <summary>Re-reads honey_history.csv when it changed (read = true), then draws the chosen view.</summary>
        public void Update(bool read = true, DateTime? nowArg = null) {
            var now = nowArg ?? DateTime.Now;
            if (read || _earned == null) {
                string stamp = "";
                try { var f = new FileInfo(_path); if (f.Exists) stamp = f.LastWriteTimeUtc.Ticks + "|" + f.Length; } catch { }
                if (stamp != _stamp || _earned == null) { _stamp = stamp; _earned = HoneyStats.Earned(HoneyStats.Samples(_path)); }
            }
            // the line views are offered only when their range holds at least 3 readings
            var lines = new Dictionary<string, List<HoneyPoint>>();
            foreach (var m in Modes.Where(x => x.Key == "15m" || x.Key == "1h" || x.Key == "Session")) {
                lines[m.Key] = HoneyStats.Line(_earned.Kept, m.Key, now);
                m.Enabled = lines[m.Key].Count >= 3; m.Changed();
            }
            // first view: the session while the macro runs, otherwise the last 14 days (until a view is picked)
            if (!_picked) { var st = _state(); _mode = (st == "Running" || st == "Paused") && lines["Session"].Count > 0 ? "Session" : "Days"; }
            if (lines.ContainsKey(_mode) && lines[_mode].Count == 0) _mode = "Days";
            foreach (var m in Modes) m.On = m.Key == _mode;

            Points = new List<HoneyPoint>(); Bars = new List<HoneyBar>(); Empty = ""; Summary = "";
            if (IsLine) {
                Points = lines[_mode];
                double total = Points.Last().Earned;
                double mins = Math.Max(1, (Points.Last().Time - Points[0].Time).TotalMinutes);
                string rate = total > 0 ? $", about {HoneyStats.Big(total * 60 / mins)} an hour" : "";
                string what = _mode == "15m" ? "Last 15 minutes" : _mode == "1h" ? "Last hour" : $"This session (from {Points[0].Time:HH:mm})";
                Summary = $"{what}: {HoneyStats.Big(total)} honey{rate}. {Points.Count} readings.";
            } else {
                Bars = BarsFor(_mode, _earned, now);
                double total = Bars.Sum(b => b.Value);
                if (total <= 0) {
                    Empty = _earned.Kept.Count < 2 ? "No honey history yet. It fills in while the macro runs: one reading every 5 minutes."
                          : _mode == "Hours" ? "No honey earned today yet." : "No honey earned in the last 14 days.";
                    Bars = new List<HoneyBar>();
                } else if (_mode == "Hours") {
                    var best = Bars.OrderByDescending(b => b.Value).First();
                    Summary = $"Today: {HoneyStats.Big(total)} honey. Best hour: {System.Text.RegularExpressions.Regex.Replace(best.Tip, @"\s{3}.*$", "")} ({HoneyStats.Big(best.Value)}).";
                } else Summary = $"Last 14 days: {HoneyStats.Big(total)} honey, {HoneyStats.Big(total / 14)} a day on average.";
            }
            foreach (var n in new[] { nameof(Mode), nameof(IsLine), nameof(Points), nameof(Bars), nameof(Empty), nameof(HasEmpty), nameof(Summary) }) OnPropertyChanged(n);
            Redraw?.Invoke();
        }

        public static List<HoneyBar> BarsFor(string mode, HoneyEarned e, DateTime now) {
            var list = new List<HoneyBar>();
            if (mode == "Hours") {
                for (int h = 0; h < 24; h++) {
                    var k = now.ToString("yyyy-MM-dd", Inv) + " " + h.ToString("00");
                    e.Hours.TryGetValue(k, out var v);
                    list.Add(new HoneyBar { Label = h % 3 == 0 ? h.ToString("00") : "", Value = v, Tip = $"{h:00}:00 to {(h + 1) % 24:00}:00   {HoneyStats.Big(v)} honey", Future = h > now.Hour });
                }
            } else {
                for (int i = 13; i >= 0; i--) {
                    var d = now.Date.AddDays(-i);
                    e.Days.TryGetValue(d.ToString("yyyy-MM-dd", Inv), out var v);
                    list.Add(new HoneyBar { Label = i % 2 == 0 ? d.ToString("d MMM", Inv) : "", Value = v, Tip = $"{d.ToString("ddd d MMM", Inv)}   {HoneyStats.Big(v)} honey" });
                }
            }
            return list;
        }
    }
}
