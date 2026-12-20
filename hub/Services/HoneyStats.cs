// Honey history and pattern results: honey samples, the chart, gathering trips and pattern statistics. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WaggleHub.Services {
    public sealed class HoneySample { public DateTime Time; public double Value; }
    public sealed class HoneyPoint { public DateTime Time; public double Earned; public double Total; }
    public sealed class GatherTrip { public string Field, Pattern, Size; public DateTime Start, End; }
    public sealed class PatternResult { public string Field { get; set; } public string Pattern { get; set; } public string Size { get; set; } public int Trips { get; set; } public double PerHour { get; set; } public double TripMinutes { get; set; } }
    public sealed class HoneyEarned { public Dictionary<string, double> Days = new Dictionary<string, double>(); public Dictionary<string, double> Hours = new Dictionary<string, double>(); public List<HoneySample> Kept; }

    public static class HoneyStats {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string HistoryPath => Path.Combine(Paths.Engine, @"settings\honey_history.csv");

        /// <summary>The engine appends "yyyy-MM-dd HH:mm,&lt;honey total&gt;" every 5 minutes while the macro runs.</summary>
        public static List<HoneySample> Samples(string path = null) {
            path = path ?? HistoryPath;
            var list = new List<HoneySample>();
            if (!File.Exists(path)) return list;
            foreach (var line in File.ReadAllLines(path)) {
                var p = line.Split(',');
                if (p.Length != 2) continue;
                if (DateTime.TryParseExact(p[0].Trim(), "yyyy-MM-dd HH:mm", Inv, DateTimeStyles.None, out var t)
                    && double.TryParse(p[1].Trim(), NumberStyles.Float, Inv, out var v) && v > 0)
                    list.Add(new HoneySample { Time = t, Value = v });
            }
            return list.OrderBy(s => s.Time).ToList();
        }

        /// <summary>Drops a reading that jumps away from both neighbours when those agree (a misread total).</summary>
        public static List<HoneySample> Kept(IList<HoneySample> s) {
            var keep = new List<HoneySample>();
            for (int i = 0; i < s.Count; i++) {
                if (i > 0 && i < s.Count - 1) {
                    double a = s[i - 1].Value, b = s[i].Value, c = s[i + 1].Value;
                    bool agree = c >= a * 0.98 && c <= a * 1.5;
                    if (agree && (b > c * 1.5 || b < a * 0.9)) continue;
                }
                keep.Add(s[i]);
            }
            return keep;
        }

        /// <summary>How much of the rise from p to q counts as earned: 0 across a gap over 20 min, a drop or a misread.</summary>
        public static double Step(HoneySample p, HoneySample q) {
            var gap = (q.Time - p.Time).TotalMinutes; var d = q.Value - p.Value;
            if (gap <= 0 || gap > 20 || d <= 0 || d > p.Value * 0.5) return 0;
            return d;
        }

        public static HoneyEarned Earned(IList<HoneySample> samples) {
            var r = new HoneyEarned { Kept = Kept(samples) };
            for (int i = 1; i < r.Kept.Count; i++) {
                var p = r.Kept[i - 1]; var q = r.Kept[i];
                var d = Step(p, q);
                if (d <= 0) continue;
                var dk = q.Time.ToString("yyyy-MM-dd", Inv); var hk = q.Time.ToString("yyyy-MM-dd HH", Inv);
                r.Days[dk] = (r.Days.TryGetValue(dk, out var x) ? x : 0) + d;
                r.Hours[hk] = (r.Hours.TryGetValue(hk, out var y) ? y : 0) + d;
            }
            return r;
        }

        /// <summary>15m / 1h: readings from that long before now. Session: the latest unbroken run (no gap over 20 min). Empty when under 3.</summary>
        public static List<HoneyPoint> Line(IList<HoneySample> k, string range, DateTime now) {
            var none = new List<HoneyPoint>();
            if (k.Count < 2) return none;
            List<HoneySample> pick;
            if (range == "15m") pick = k.Where(s => s.Time >= now.AddMinutes(-15) && s.Time <= now).ToList();
            else if (range == "1h") pick = k.Where(s => s.Time >= now.AddHours(-1) && s.Time <= now).ToList();
            else {
                int start = k.Count - 1;
                while (start > 0 && (k[start].Time - k[start - 1].Time).TotalMinutes <= 20) start--;
                pick = k.Skip(start).ToList();
            }
            if (pick.Count < 3) return none;
            double sum = 0; var outp = new List<HoneyPoint>();
            for (int i = 0; i < pick.Count; i++) {
                if (i > 0) sum += Step(pick[i - 1], pick[i]);
                outp.Add(new HoneyPoint { Time = pick[i].Time, Earned = sum, Total = pick[i].Value });
            }
            return outp;
        }

        static readonly Regex LogLine = new Regex(@"^\[(\d\d)/(\d\d)\]\[(\d\d):(\d\d):(\d\d)\]\s*(.*)$");
        static readonly Regex BeginEnd = new Regex(@"^(Begin|End): Macro");
        static readonly Regex Gathering = new Regex(@"^Gathering: (?!Ended)(.+?) - Limit [\d:]+ - (.+?) - (XS|S|M|L|XL)\b");

        /// <summary>A trip runs from one "Gathering: ..." line to the next; a Begin/End of the macro in between drops it.</summary>
        public static List<GatherTrip> Trips(IEnumerable<string> lines, DateTime now) {
            var trips = new List<GatherTrip>(); GatherTrip cur = null;
            foreach (var l in lines) {
                var m = LogLine.Match(l);
                if (!m.Success) continue;
                DateTime t;
                try { t = new DateTime(now.Year, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value)); }
                catch { continue; }
                if (t > now.AddDays(1)) t = t.AddYears(-1);
                var text = m.Groups[6].Value;
                if (BeginEnd.IsMatch(text)) { cur = null; continue; }
                var g = Gathering.Match(text);
                if (!g.Success) continue;
                var next = new GatherTrip { Field = Regex.Replace(g.Groups[1].Value, " - Boosted$", " (boosted)"), Pattern = g.Groups[2].Value, Size = g.Groups[3].Value, Start = t };
                if (cur != null) {
                    var mins = (t - cur.Start).TotalMinutes;
                    if (mins > 1 && mins <= 120) { cur.End = t; trips.Add(cur); }
                }
                cur = next;
            }
            return trips;
        }

        /// <summary>Honey per hour for each field + pattern + size, best first.</summary>
        public static List<PatternResult> Patterns(IList<GatherTrip> trips, IList<HoneySample> s) {
            var groups = new List<(string key, string field, string pattern, string size, int trips, double honey, double hours)>();
            var index = new Dictionary<string, int>();
            int i = 0;
            foreach (var tr in trips.OrderBy(x => x.Start)) {
                while (i + 1 < s.Count && s[i + 1].Time <= tr.Start) i++;
                var before = s.Count > 0 && s[i].Time <= tr.Start ? s[i] : null;
                var inTrip = new List<HoneySample>();
                for (int j = i; j < s.Count && s[j].Time <= tr.End; j++) if (s[j].Time > tr.Start) inTrip.Add(s[j]);
                if (inTrip.Count < 1 || before == null) continue;
                var all = new List<HoneySample> { before }; all.AddRange(inTrip);
                var honey = Earned(all).Days.Values.Sum();
                var k = tr.Field + "|" + tr.Pattern + "|" + tr.Size;
                if (!index.TryGetValue(k, out var gi)) { gi = groups.Count; index[k] = gi; groups.Add((k, tr.Field, tr.Pattern, tr.Size, 0, 0, 0)); }
                var g = groups[gi];
                groups[gi] = (g.key, g.field, g.pattern, g.size, g.trips + 1, g.honey + honey, g.hours + (tr.End - tr.Start).TotalHours);
            }
            return groups.Select(g => new PatternResult { Field = g.field, Pattern = g.pattern, Size = g.size, Trips = g.trips,
                PerHour = g.hours > 0 ? g.honey / g.hours : 0, TripMinutes = g.hours * 60 / g.trips }).OrderByDescending(r => r.PerHour).ToList();
        }

        /// <summary>1.2K, 3.4M, 5.67B ....</summary>
        public static string Big(double n) {
            if (n >= 1e15) return (n / 1e15).ToString("0.##", Inv) + "Q";
            if (n >= 1e12) return (n / 1e12).ToString("0.##", Inv) + "T";
            if (n >= 1e9) return (n / 1e9).ToString("0.##", Inv) + "B";
            if (n >= 1e6) return (n / 1e6).ToString("0.#", Inv) + "M";
            if (n >= 1e3) return (n / 1e3).ToString("0.#", Inv) + "K";
            return n.ToString("0", Inv);
        }
    }
}
