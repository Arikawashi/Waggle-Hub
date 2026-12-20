// About page. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class Headline { public string Glyph { get; set; } public string Title { get; set; } public string Text { get; set; } }
    public sealed class Fact { public string Label { get; set; } public string Value { get; set; } }
    public sealed class CreatorLink { public string Name { get; set; } public string Url { get; set; } public string Tip { get; set; } public string Color { get; set; } public string PathData { get; set; } }
#if !PUBLIC
    public sealed class DoneRow { public string Title { get; set; } public string Text { get; set; } public Badge Date { get; set; } public bool HasDate => !string.IsNullOrEmpty(Date?.Text); }
    public sealed class DoneArea { public string Name { get; set; } public Badge Count { get; set; } public List<DoneRow> Rows { get; set; } }
    public sealed class RoadRow { public bool Done { get; set; } public string Title { get; set; } public string Text { get; set; } }
    public sealed class RoadArea { public string Title { get; set; } public Badge Count { get; set; } public List<RoadRow> Rows { get; set; } }
#endif

    public sealed class AboutViewModel : ObservableObject {
        public AboutViewModel(Action<string, string> toast) {
            Version = AppInfo.Version;
            Facts = new List<Fact> {
                new Fact { Label = "Waggle Hub", Value = AppInfo.Version }, new Fact { Label = "Waggle Engine", Value = AppInfo.EngineVersion },
                new Fact { Label = "Edition", Value = AppInfo.IsDeveloper ? "Developer" : AppInfo.Channel == "Stable" ? "Stable" : AppInfo.Channel + " release" },
                new Fact { Label = "Licence", Value = "GNU GPL v3.0" } };
            Credits = new List<Fact> {
                new Fact { Label = "Made by", Value = AppInfo.Creator }, new Fact { Label = "Engine", Value = "Waggle Engine" },
                new Fact { Label = "Hub", Value = "Waggle Hub" }, new Fact { Label = "Made with", Value = "AutoHotkey v2, C# and WPF" } };
            // the three headline features of this version (everything else is in Finished)
            Headlines = new List<Headline> {
                new Headline { Glyph = "\uE80F", Title = "Quick settings on Home", Text = "Field, pattern, time, bag, hive slot and auto-stop right on Home, plus an honest Ready / Not ready that names what to fix." },
                new Headline { Glyph = "\uE77B", Title = "Profiles", Text = "Save your whole setup under a name and switch back in one click. Discord details and your hive slot are never included." },
                new Headline { Glyph = "\uE721", Title = "Search everything with Ctrl+K", Text = "Type what you want, like \"hive\" or \"logs\", and jump straight to the setting, page or profile." } };
            // logos: Simple Icons (CC0); the names and logos belong to Discord, Roblox and GitHub
            Links = new List<CreatorLink> {
                new CreatorLink { Name = "Discord", Url = AppInfo.DiscordInvite, Tip = "Waggle Hub Discord server: get help, news and updates", Color = "#5865F2", PathData = LogoPaths.Discord },
                new CreatorLink { Name = "Roblox", Url = AppInfo.RobloxProfile, Tip = "Arikawashi on Roblox", PathData = LogoPaths.Roblox },
                new CreatorLink { Name = "GitHub", Url = AppInfo.GitHub, Tip = "Arikawashi on GitHub", PathData = LogoPaths.GitHub } };

            ReleaseNotes = ReadReleaseNotes(Path.Combine(Paths.Root, ReleaseNotesFile), out var notesFor);
            ReleaseNotesTitle = notesFor == "" ? "Release notes" : "What's new in " + notesFor;
            // the public links: repository (releases and source), documentation and bug reports
            OpenUrlCommand = new RelayCommand(p => Open((string)p));
#if !PUBLIC
            var done = ProjectDocs.Done();
            DoneCount = done.Count + " items";
            var inv = CultureInfo.InvariantCulture;
            Done = done.GroupBy(d => d.Area).OrderBy(g => g.Min(d => d.Order)).Select(g => new DoneArea {
                Name = g.Key, Count = new Badge { Text = g.Count().ToString(), Kind = "ok" },
                Rows = g.Select(d => new DoneRow { Title = d.Title + ". ", Text = d.Text,
                    Date = new Badge { Text = DateTime.TryParseExact(d.Date, "yyyy-MM-dd", inv, DateTimeStyles.None, out var dt) ? dt.ToString("d MMM", inv) : "" } }).ToList()
            }).ToList();
            Roadmap = ProjectDocs.Roadmap().Select(g => {
                int n = g.Items.Count(i => i.Done), open = g.Items.Count - n;
                return new RoadArea { Title = g.Title, Count = new Badge { Text = n > 0 ? $"{n} of {g.Items.Count} done" : $"{open} open", Kind = open == 0 ? "ok" : "muted" },
                    Rows = g.Items.Select(i => new RoadRow { Done = i.Done, Title = string.IsNullOrEmpty(i.Title) ? "" : i.Title + " ", Text = i.Text }).ToList() };
            }).ToList();
            RoadmapFound = File.Exists(ProjectDocs.RoadmapPath);
            FinishedNote = $"Finished so far: {done.Count} items (DONE.md).";
#endif

            OpenLinkCommand = new RelayCommand(p => { var l = (CreatorLink)p; if (!string.IsNullOrEmpty(l.Url)) Open(l.Url); });
            OpenFileCommand = new RelayCommand(p => {
                var f = Path.Combine(Paths.Root, (string)p);   // paths from the Waggle Hub folder
                if (File.Exists(f)) Process.Start("notepad.exe", "\"" + f + "\"")?.Dispose(); else toast(Path.GetFileName(f) + " was not found.", "warn");
            });
        }

        static void Open(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }

        public string Version { get; }
        public Badge VersionBadge => new Badge { Text = "v" + Version, Kind = "gold" };
        public string LatestSubtitle => $"The three biggest changes in Waggle Hub {Version}.";
        public List<Fact> Facts { get; }
        public List<Fact> Credits { get; }
        public List<Headline> Headlines { get; }
        public List<CreatorLink> Links { get; }
#if !PUBLIC
        public List<DoneArea> Done { get; }
        public string DoneCount { get; }
        public List<RoadArea> Roadmap { get; }
        public bool RoadmapFound { get; }
        public string FinishedNote { get; }
#endif
        public ICommand OpenLinkCommand { get; }
        public ICommand OpenFileCommand { get; }
        public ICommand OpenUrlCommand { get; }

        // ---- editions: the Developer Edition shows the internal planning (Finished, Roadmap, the development changelog)
        public bool ShowDeveloper => AppInfo.IsDeveloper;
        public string RepositoryUrl => AppInfo.Repository;
        public string IssuesUrl => AppInfo.Issues;
        public const string ReleaseNotesFile = @"docs\public\RELEASE_NOTES.md";
        public const string UserGuideFile = @"docs\public\USER_GUIDE.md";
        public List<string> ReleaseNotes { get; }
        public string ReleaseNotesTitle { get; }

        /// <summary>The bullet points of the first "## version" section of the release notes, and that version.</summary>
        public static List<string> ReadReleaseNotes(string file, out string version) {
            version = ""; var list = new List<string>();
            if (!File.Exists(file)) return list;
            bool inFirst = false;
            foreach (var l in File.ReadAllLines(file, System.Text.Encoding.UTF8)) {
                if (l.StartsWith("## ")) { if (inFirst) break; inFirst = true; version = l.Substring(3).Trim(); continue; }
                if (inFirst && l.StartsWith("- ")) list.Add(l.Substring(2).Replace("**", "").Replace("`", "").Trim());
            }
            return list;
        }
    }
}
