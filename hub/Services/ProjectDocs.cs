// Reads docs\private\DONE.md and ROADMAP.md for the About page. Copyright (C) Arikawashi. GPL-3.0.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WaggleHub.Services {
    public sealed class DoneEntry { public string Area, Date, Title, Text; public int Order; }
    public sealed class RoadmapItem { public bool Done; public string Title, Text; }
    public sealed class RoadmapGroup { public string Title; public List<RoadmapItem> Items = new List<RoadmapItem>(); }

    public static class ProjectDocs {
        public static string DonePath => Path.Combine(Paths.Root, @"docs\private\DONE.md");
        public static string RoadmapPath => Path.Combine(Paths.Root, @"docs\private\ROADMAP.md");

        static readonly Regex Heading2 = new Regex(@"^##\s+(.+)");
        static readonly Regex DoneLine = new Regex(@"^\s*-\s+\*\*(.+?)\*\*\s*(.*)$");
        static readonly Regex Dated = new Regex(@"^(\d{4}-\d{2}-\d{2})(?:/\d{2})?\s*\S\s*(.+)$");

        /// <summary>"## Area" headings, then "- **YYYY-MM-DD · Title.** details" lines (the date is optional).</summary>
        public static List<DoneEntry> Done(string path = null) {
            var list = new List<DoneEntry>();
            path = path ?? DonePath;
            if (!File.Exists(path)) return list;
            string area = "Other"; int i = 0;
            foreach (var l in File.ReadAllLines(path, Encoding.UTF8)) {
                var h = Heading2.Match(l);
                if (h.Success) { area = h.Groups[1].Value.Trim(); continue; }
                var m = DoneLine.Match(l);
                if (!m.Success) continue;
                var title = m.Groups[1].Value.Trim();
                var rest = m.Groups[2].Value.Replace("**", "").Replace("`", "").Trim();
                var date = "";
                var d = Dated.Match(title);
                if (d.Success) { date = d.Groups[1].Value; title = d.Groups[2].Value; }
                list.Add(new DoneEntry { Area = area, Date = date, Title = title.Replace("`", "").TrimEnd('.'), Text = rest, Order = ++i });
            }
            return list;
        }

        static readonly Regex AnyHeading = new Regex(@"^#{1,3}\s+(.+)");
        static readonly Regex Task = new Regex(@"^\s*[-*]\s+\[( |x)\]\s+(.+)");
        static readonly Regex Bold = new Regex(@"^\*\*(.+?)\*\*\s*(.*)$");

        /// <summary>Headings with their "- [ ]" / "- [x]" items, in file order (the file is ordered by importance).</summary>
        public static List<RoadmapGroup> Roadmap(string path = null) {
            var groups = new List<RoadmapGroup>();
            path = path ?? RoadmapPath;
            if (!File.Exists(path)) return groups;
            RoadmapGroup cur = null;
            foreach (var l in File.ReadAllLines(path, Encoding.UTF8)) {
                var h = AnyHeading.Match(l);
                if (h.Success) { cur = new RoadmapGroup { Title = h.Groups[1].Value }; groups.Add(cur); continue; }
                var t = Task.Match(l);
                if (!t.Success) continue;
                if (cur == null) { cur = new RoadmapGroup { Title = "To do" }; groups.Add(cur); }
                var text = t.Groups[2].Value.Replace("`", "");
                var b = Bold.Match(text);
                cur.Items.Add(b.Success
                    ? new RoadmapItem { Done = t.Groups[1].Value == "x", Title = b.Groups[1].Value, Text = b.Groups[2].Value.Replace("**", "") }
                    : new RoadmapItem { Done = t.Groups[1].Value == "x", Title = "", Text = text.Replace("**", "") });
            }
            return groups.Where(g => g.Items.Count > 0).ToList();
        }
    }
}
