// Reads settings\debug_log.txt and works out the macro's state. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WaggleHub.Services {
    public sealed class LogEntry {
        public DateTime? Time;
        public string Text, State, Objective;
    }

    public sealed class MacroState {
        public bool Open;
        public string State = "Not open";   // Not open / Stopped / Running / Paused / Error
        public bool Locked;
        public string Task = "", Field = "", Pattern = "", Error = "";
        public DateTime? LimitEnd, BeganAt;
    }

    public sealed class EngineLog {
        static readonly Regex Line = new Regex(@"^\[(\d\d)/(\d\d)\]\[(\d\d):(\d\d):(\d\d)\]\s*(.*)$", RegexOptions.Compiled);
        static readonly Regex Limit = new Regex(@"Limit\s+(\d+):(\d+)", RegexOptions.Compiled);
        static readonly string[] MovedOn = { "Traveling", "Resetting", "Converting", "Collecting", "Killing", "Going", "Stopped" };

        DateTime _stamp = DateTime.MinValue; long _size = -1;
        List<LogEntry> _entries = new List<LogEntry>();

        /// <summary>True when the file changed since the last call to Entries.</summary>
        public bool Changed { get; private set; }

        /// <summary>The last 400 log lines, parsed; re-read only when the file changed.</summary>
        public List<LogEntry> Entries() {
            Changed = false;
            var fi = new FileInfo(Paths.DebugLog);
            if (!fi.Exists) { _entries = new List<LogEntry>(); return _entries; }
            if (fi.LastWriteTimeUtc == _stamp && fi.Length == _size) return _entries;
            _stamp = fi.LastWriteTimeUtc; _size = fi.Length; Changed = true;
            _entries = Parse(ReadTail(fi.FullName, 400));
            return _entries;
        }

        static List<string> ReadTail(string path, int lines) {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                long start = Math.Max(0, fs.Length - 128 * 1024);
                fs.Seek(start, SeekOrigin.Begin);
                string text;
                using (var sr = new StreamReader(fs, Encoding.UTF8, true)) text = sr.ReadToEnd();
                var all = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                int from = start > 0 ? 1 : 0;   // first line may be cut in half
                var res = new List<string>();
                for (int i = Math.Max(from, all.Length - lines); i < all.Length; i++) res.Add(all[i]);
                return res;
            }
        }

        static List<LogEntry> Parse(List<string> raw) {
            var list = new List<LogEntry>(raw.Count);
            int year = DateTime.Now.Year;
            foreach (var l in raw) {
                var m = Line.Match(l);
                if (!m.Success) continue;
                DateTime? t = null;
                try {
                    var d = new DateTime(year, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                        int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value));
                    if (d > DateTime.Now.AddDays(1)) d = d.AddYears(-1);
                    t = d;
                } catch (ArgumentOutOfRangeException) { }
                var text = m.Groups[6].Value;
                int c = text.IndexOf(':');
                var state = c >= 0 ? text.Substring(0, c) : text;
                var obj = c >= 0 ? text.Substring(c + 1).TrimStart() : "";
                list.Add(new LogEntry { Time = t, Text = text, State = state.Trim(), Objective = obj });
            }
            return list;
        }

        /// <summary>The macro's state from the engine's window and settings.</summary>
        public MacroState State(bool engineOpen) {
            var s = new MacroState { Open = engineOpen };
            if (!engineOpen) return s;
            var entries = Entries();
            int startIdx = -1;
            for (int i = entries.Count - 1; i >= 0; i--) if (entries[i].Text.StartsWith("Startup: UI", StringComparison.OrdinalIgnoreCase)) { startIdx = i; break; }
            var session = startIdx >= 0 ? entries.GetRange(startIdx, entries.Count - startIdx) : entries;
            int begin = -1, end = -1;
            for (int i = 0; i < session.Count; i++) {
                if (session[i].Text.StartsWith("Begin: Macro", StringComparison.OrdinalIgnoreCase)) begin = i;
                if (session[i].Text.StartsWith("End: Macro", StringComparison.OrdinalIgnoreCase)) end = i;
            }
            s.State = "Stopped";
            if (begin >= 0 && begin > end) {
                s.State = "Running"; s.Locked = true; s.BeganAt = session[begin].Time;
                var last = session[session.Count - 1];
                if (last.State == "Paused") s.State = "Paused";
                s.Task = last.Text;
                for (int i = session.Count - 1; i > begin; i--) {
                    var e = session[i];
                    if (e.State != "Gathering") continue;
                    var parts = Regex.Split(e.Objective, @"\s+-\s+");
                    s.Field = parts[0];
                    if (parts.Length >= 4) s.Pattern = parts[2] + " " + parts[3];
                    if (parts.Length >= 2 && e.Time.HasValue) {
                        var lm = Limit.Match(parts[1]);
                        if (lm.Success) s.LimitEnd = e.Time.Value.AddMinutes(int.Parse(lm.Groups[1].Value)).AddSeconds(int.Parse(lm.Groups[2].Value));
                    }
                    for (int j = i + 1; j < session.Count; j++)
                        if (Array.IndexOf(MovedOn, session[j].State) >= 0) { s.Field = ""; s.Pattern = ""; s.LimitEnd = null; break; }
                    break;
                }
            }
            if (end >= 1 && end > begin) {
                var before = session[end - 1];
                if (before.State == "Stopped") { s.State = "Error"; s.Error = before.Objective; }
            }
            return s;
        }

        /// <summary>The kind of a log line (for its icon and colour).</summary>
        public static string Kind(LogEntry e) {
            var st = e.State;
            if (Regex.IsMatch(st, "^(Error|Failed|Stopped|Disconnected)$")) return "error";
            if (Regex.IsMatch(st, "^(Warning|Missing|Aborting|Interrupted)$")) return "warn";
            if (st == "Waggle") return Regex.IsMatch(e.Objective, "could not|failed|not found|missing|skipped", RegexOptions.IgnoreCase) ? "warn" : "info";
            if (Regex.IsMatch(st, "^(Completed|Claimed|Defeated|Collected|Confirmed|Boosted)$")) return "ok";
            if (Regex.IsMatch(st, "^(Begin|End|Startup)$")) return "session";
            return "info";
        }
    }
}
