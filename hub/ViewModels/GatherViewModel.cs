// Gather page (presets, profiles, the field overview, pattern results with the pattern trial,
// and one tab per field). Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using WaggleHub.Controls;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class PresetRow { public string Name { get; set; } public string Label { get; set; } public string Glyph { get; set; } public string Help { get; set; } }
    public sealed class ProfileRow { public string Name { get; set; } public string Help { get; set; } }
    public sealed class PatternRow { public string Field { get; set; } public string Pattern { get; set; } public string Size { get; set; } public string Trips { get; set; } public string PerHour { get; set; } public bool Best { get; set; } public string Length { get; set; } }

    /// <summary>One field's settings (fields 2 and 3 can be "None", which greys out the rest).</summary>
    public sealed class FieldPanel : ObservableObject {
        readonly SettingsStore _s;
        public FieldPanel(SettingsStore s, int n) {
            _s = s; N = n;
            Setting G(string k) => s.For("Gather", k + n);
            Name = G("FieldName"); Pattern = G("FieldPattern"); Size = G("FieldPatternSize"); Reps = G("FieldPatternReps"); Mins = G("FieldUntilMins"); Pack = G("FieldUntilPack");
            Return = G("FieldReturnType"); Drift = G("FieldDriftCheck"); Shift = G("FieldPatternShift"); InvFB = G("FieldPatternInvertFB"); InvLR = G("FieldPatternInvertLR");
            RotDir = G("FieldRotateDirection"); RotTimes = G("FieldRotateTimes"); SprLoc = G("FieldSprinklerLoc"); SprDist = G("FieldSprinklerDist");
            Name.PropertyChanged += (o, e) => { OnPropertyChanged(nameof(IsOn)); OnPropertyChanged(nameof(Dim)); Changed(); };
            foreach (var x in new[] { Pattern, Size, Reps, SprLoc }) x.PropertyChanged += (o, e) => Changed();
        }
        void Changed() => PreviewChanged?.Invoke();
        public event Action PreviewChanged;

        public int N { get; }
        public string Title => "Field " + N;
        public string Subtitle => N == 1 ? "The main field." : "Choose None to skip this field.";
        public string NameChoices => N == 1 ? string.Join("|", FieldData.Fields) : "None|" + string.Join("|", FieldData.Fields);
        public bool IsOn => N == 1 || (Name.Value != "None");
        public double Dim => IsOn ? 1 : 0.4;
        public Setting Name { get; } public Setting Pattern { get; } public Setting Size { get; } public Setting Reps { get; } public Setting Mins { get; } public Setting Pack { get; }
        public Setting Return { get; } public Setting Drift { get; } public Setting Shift { get; } public Setting InvFB { get; } public Setting InvLR { get; }
        public Setting RotDir { get; } public Setting RotTimes { get; } public Setting SprLoc { get; } public Setting SprDist { get; }
    }

    public sealed class GatherViewModel : ObservableObject, IRefreshPage {
        readonly PageContext _ctx;
        readonly SettingsStore _s;
        readonly Profiles _profiles;
        string _statsStamp = "";

        public GatherViewModel(PageContext ctx) {
            _ctx = ctx; _s = ctx.Store; _profiles = new Profiles(_s);
            PresetCards = PresetsViewModel.For(ctx);
            Fields = Enumerable.Range(1, 3).Select(n => new FieldPanel(_s, n)).ToList();
            foreach (var f in Fields) foreach (var x in new[] { f.Name, f.Mins, f.Pack, f.Return }) x.PropertyChanged += (o, e) => OnPropertyChanged(nameof(RotationText));
            foreach (var k in new[] { "WaggleTrialPatterns", "WaggleTrialTrips", "WaggleTrialDone", "FieldName1" }) _s.For("Gather", k).PropertyChanged += (o, e) => { OnPropertyChanged(nameof(TrialText)); RefreshTrialChips(); };
            foreach (var k in new[] { "FieldPattern1", "FieldPatternSize1", "FieldName1" }) _s.For("Gather", k).PropertyChanged += (o, e) => UpdateBest();
            TrialChips = FieldData.Patterns.Select(p => new TrialChip(this, p)).ToList();

            RecommendedCommand = new RelayCommand(p => Recommended(int.Parse((string)p)));
            SaveProfileCommand = new RelayCommand(SaveProfile);
            LoadProfileCommand = new RelayCommand(p => LoadProfile((string)p));
            RenameProfileCommand = new RelayCommand(p => RenameProfile((string)p));
            CopyProfileCommand = new RelayCommand(p => { var pr = _profiles.Find((string)p); if (pr == null) { DrawProfiles(); return; } var n = _profiles.Copy(pr); DrawProfiles(); _ctx.Toast($"Made a copy: '{n}'.", "ok"); });
            DeleteProfileCommand = new RelayCommand(p => DeleteProfile((string)p));
            StatsCommand = new RelayCommand(() => _ = UpdateStats(true));
            StopTrialCommand = new RelayCommand(() => { _s.Set("Gather", "WaggleTrialPatterns", ""); _s.Set("Gather", "WaggleTrialDone", "0"); });
            UseBestCommand = new RelayCommand(UseBest);
            DrawProfiles();
            Setups.ProfilesChanged += () => { if (!_drawing) { _drawing = true; DrawProfiles(); _drawing = false; } };
            _ = UpdateStats(false);
        }

        public void Refresh() { _ = UpdateStats(false); }

        // ---------------------------------------------------------------- tabs
        string _tab = "1";
        public string Tab { get => _tab; set { if (Set(ref _tab, value)) OnPropertyChanged(nameof(Current)); } }
        public FieldPanel Current => Fields[int.Parse(_tab) - 1];
        public List<FieldPanel> Fields { get; }
        public List<string> Patterns => FieldData.Patterns;
        public string PatternChoices => string.Join("|", FieldData.Patterns);
        public string SprinklerChoices => string.Join("|", FieldData.SprinklerSpots);

        // ---------------------------------------------------------------- presets and the recommended setup
        /// <summary>The preset cards (shared with Home).</summary>
        public PresetsViewModel PresetCards { get; }
        public event System.Action ProfilesChanged;
        public ICommand RecommendedCommand { get; }

        public void LoadPreset(string name) => PresetCards.Apply(PresetCards.Card(name));

        public void Recommended(int n) {
            var field = _s.Get("Gather", "FieldName" + n);
            if (!FieldData.Defaults.TryGetValue(field, out var d)) { _ctx.Toast($"No recommended setup for '{field}'.", "warn"); return; }
            foreach (var kv in FieldData.Map) if (d.TryGetValue(kv.Key, out var v)) _s.Set("Gather", kv.Value + n, v);
            _ctx.Toast($"Loaded the recommended setup for {field}. Save to keep it.", "ok");
        }

        // ---------------------------------------------------------------- profiles
        string _newName = "";
        public string NewProfileName { get => _newName; set => Set(ref _newName, value); }
        public List<ProfileRow> ProfileRows { get; private set; }
        public bool HasProfiles => ProfileRows.Count > 0;
        public ICommand SaveProfileCommand { get; }
        public ICommand LoadProfileCommand { get; }
        public ICommand RenameProfileCommand { get; }
        public ICommand CopyProfileCommand { get; }
        public ICommand DeleteProfileCommand { get; }
        public Profiles Store => _profiles;

        bool _drawing;
        public void DrawProfiles() {
            ProfileRows = _profiles.All().Select(p => new ProfileRow { Name = p.Name, Help = $"Saved {p.Saved} · {p.Values.Count} settings" }).ToList();
            OnPropertyChanged(nameof(ProfileRows)); OnPropertyChanged(nameof(HasProfiles));
            ProfilesChanged?.Invoke();
            if (!_drawing) { _drawing = true; Setups.RaiseProfilesChanged(); _drawing = false; }
        }

        void SaveProfile() {
            var name = (NewProfileName ?? "").Trim();
            if (name == "") { _ctx.Toast("Type a name for the profile first.", "warn"); return; }
            var existing = _profiles.Find(name);
            if (existing != null) {
                if (MessageBox.Show(Application.Current.MainWindow, $"There is already a profile called '{name}'. Replace it with the setup you have now?", "Waggle Hub", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _profiles.Write(name, null, existing.File);
            } else {
                try { _profiles.Write(name); } catch (Exception ex) { _ctx.Toast(ex.Message, "warn"); return; }
            }
            NewProfileName = "";
            DrawProfiles();
            _ctx.Toast($"Saved the profile '{name}'.", "ok");
        }

        void LoadProfile(string name) { if (!Setups.Use(_ctx, _profiles, "profile", name)) DrawProfiles(); }

        void RenameProfile(string name) {
            var p = _profiles.Find(name); if (p == null) { DrawProfiles(); return; }
            var nw = TextDialog.Ask("Rename profile", $"New name for '{name}':", name);
            if (string.IsNullOrEmpty(nw) || nw == name) return;
            try { _profiles.Rename(p, nw); DrawProfiles(); _ctx.Toast($"Renamed to '{nw}'.", "ok"); } catch (Exception ex) { _ctx.Toast(ex.Message, "warn"); }
        }

        void DeleteProfile(string name) {
            var p = _profiles.Find(name); if (p == null) { DrawProfiles(); return; }
            if (MessageBox.Show(Application.Current.MainWindow, $"Delete the profile '{name}'?\n\nIt goes to the Recycle Bin, so you can bring it back from there. Your current settings don't change.",
                    "Waggle Hub", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try { _profiles.Remove(p); DrawProfiles(); _ctx.Toast($"Deleted '{name}' (it is in the Recycle Bin).", "ok"); } catch (Exception ex) { _ctx.Toast("Could not delete: " + ex.Message, "warn"); }
        }

        // ---------------------------------------------------------------- the three fields at a glance
        /// <summary>"Gathers Pine Tree for 10 min (or until the bag is 95% full), walk home to make honey, then again."</summary>
        public string RotationText {
            get {
                var parts = new List<string>();
                for (int n = 1; n <= 3; n++) {
                    var f = _s.Get("Gather", "FieldName" + n);
                    if (n > 1 && (f == "None" || string.IsNullOrEmpty(f))) continue;
                    var back = _s.Get("Gather", "FieldReturnType" + n) == "Reset" ? "reset" : "walk";
                    parts.Add($"{f} for {_s.Get("Gather", "FieldUntilMins" + n)} min (or until the bag is {_s.Get("Gather", "FieldUntilPack" + n)}% full), {back} home to make honey");
                }
                return parts.Count == 1 ? $"Gathers {parts[0]}, then again." : $"Gathers {string.Join("; then ", parts)}; then starts again with field 1.";
            }
        }

        // ---------------------------------------------------------------- pattern results and the pattern trial
        public List<PatternRow> StatRows { get; private set; } = new List<PatternRow>();
        public bool HasStats => StatRows.Count > 0;
        public bool FewTrips { get; private set; }
        PatternResult _best;
        public bool HasBest { get; private set; }
        public string BestText => _best == null ? "" : $"Use best: {_best.Pattern} {_best.Size}";
        public ICommand StatsCommand { get; }
        public ICommand UseBestCommand { get; }
        List<PatternResult> _rows = new List<PatternResult>();

        static string Stamp(string f) { try { var i = new FileInfo(f); return i.Exists ? i.Length + "/" + i.LastWriteTimeUtc.Ticks : "-"; } catch { return "-"; } }

        public async Task UpdateStats(bool force) {
            var stamp = Stamp(Paths.DebugLog) + "|" + Stamp(HoneyStats.HistoryPath);
            if (!force && stamp == _statsStamp) return;
            _statsStamp = stamp;
            var rows = await Task.Run(() => {
                string[] lines;
                try { using (var fs = new FileStream(Paths.DebugLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs)) lines = r.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToArray(); }
                catch { lines = new string[0]; }
                return HoneyStats.Patterns(HoneyStats.Trips(lines, DateTime.Now), HoneyStats.Samples());
            });
            ShowStats(rows);
        }

        public void ShowStats(List<PatternResult> rows) {
            _rows = rows;
            StatRows = rows.Select((r, i) => new PatternRow { Field = r.Field, Pattern = r.Pattern, Size = r.Size, Trips = r.Trips.ToString(), PerHour = HoneyStats.Big(r.PerHour),
                Best = i == 0 && rows.Count > 1, Length = r.TripMinutes.ToString("0", CultureInfo.InvariantCulture) + " min" }).ToList();
            FewTrips = rows.Any(r => r.Trips < 5);
            OnPropertyChanged(nameof(StatRows)); OnPropertyChanged(nameof(HasStats)); OnPropertyChanged(nameof(FewTrips));
            UpdateBest();
        }

        /// <summary>The best row for field 1's field with at least 3 trips, offered when it differs from field 1's pattern.</summary>
        void UpdateBest() {
            var f = _s.Get("Gather", "FieldName1");
            _best = _rows.Where(r => r.Field == f && r.Trips >= 3).OrderByDescending(r => r.PerHour).FirstOrDefault();
            HasBest = _best != null && (_best.Pattern != _s.Get("Gather", "FieldPattern1") || _best.Size != _s.Get("Gather", "FieldPatternSize1"));
            OnPropertyChanged(nameof(HasBest)); OnPropertyChanged(nameof(BestText));
        }

        void UseBest() {
            if (_best == null) return;
            var b = _best;
            _s.Set("Gather", "FieldPattern1", b.Pattern); _s.Set("Gather", "FieldPatternSize1", b.Size);
            _s.Set("Gather", "WaggleTrialPatterns", ""); _s.Set("Gather", "WaggleTrialDone", "0");
            _ctx.Toast($"Field 1 set to {b.Pattern} {b.Size}. Save to keep it.", "ok");
        }

        public sealed class TrialChip : ObservableObject {
            readonly GatherViewModel _vm;
            public TrialChip(GatherViewModel vm, string p) { _vm = vm; Pattern = p; }
            public string Pattern { get; }
            public bool On { get => _vm.TrialList().Contains(Pattern); set => _vm.SetTrial(Pattern, value); }
            public void Changed() => OnPropertyChanged(nameof(On));
        }
        public List<TrialChip> TrialChips { get; }
        public ICommand StopTrialCommand { get; }

        public List<string> TrialList() => (_s.Get("Gather", "WaggleTrialPatterns") ?? "").Split(',').Select(x => x.Trim()).Where(x => x != "").ToList();

        void SetTrial(string pattern, bool on) {
            var list = TrialList().Where(x => x != pattern).ToList();
            if (on) list.Add(pattern);
            _s.Set("Gather", "WaggleTrialPatterns", string.Join(",", list));
            _s.Set("Gather", "WaggleTrialDone", "0");   // a new choice starts the count again
        }
        void RefreshTrialChips() { if (TrialChips != null) foreach (var c in TrialChips) c.Changed(); }

        public string TrialText {
            get {
                var list = TrialList();
                if (list.Count == 0) return "No trial set.";
                if (list.Count == 1) return $"Only {list[0]} is picked: pick at least one more to compare.";
                int per = Math.Max(1, (int)_s.GetNumber("Gather", "WaggleTrialTrips", 5)); int total = list.Count * per;
                int done = Math.Min(total, (int)_s.GetNumber("Gather", "WaggleTrialDone", 0));
                var f = _s.Get("Gather", "FieldName1");
                if (done >= total) return $"Trial finished ({total} trips on {f}). Compare the patterns above and press Use best; until then field 1 uses its own pattern again.";
                return $"Trial: {done} of {total} trips done on {f} ({string.Join(", ", list)}, {per} each). Field 1's own pattern is used again afterwards.";
            }
        }
    }
}
