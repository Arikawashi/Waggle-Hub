// Ctrl+K search over pages, settings, presets, profiles, documents and a few safe actions.
// It only navigates or runs harmless actions (open a page, a document, the log or the settings folder, load a preset as
// unsaved changes). Nothing that changes the game, restarts or deletes anything runs from here. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WaggleHub.Controls;
using WaggleHub.Services;
using WaggleHub.ViewModels;

namespace WaggleHub.Views {
    public sealed class PaletteItem {
        public string Group, Title, Sub, Words, Kind, Target;
        public SettingRow Row;
    }

    public sealed class Palette : Grid {
        // extra words people search with, added to the results whose title matches
        static readonly string[][] Synonyms = {
            new[] { "Hive slot", "hive number my hive which hive" }, new[] { "Motion", "animation animations reduce motion effects" },
            new[] { "Pattern", "gathering pattern shape gather pattern" }, new[] { "Discord|Webhook|Bot|Ping|Screenshot", "notifications messages alerts" },
            new[] { "Planter", "planters nectar" }, new[] { "Movement speed", "movespeed speed walk" },
            new[] { "Hotkey|^Start$|^Pause$|^Stop$", "keys keyboard shortcut" }, new[] { "Debug log|log", "logs log file" },
            new[] { "Back up|Restore", "backup restore settings save copy" }, new[] { "New profile", "profiles save setup config" },
            new[] { "Field", "gather field" }, new[] { "Reconnect|Rejoin", "disconnect private server join" } };
        static readonly Dictionary<string, int> GroupOrder = new Dictionary<string, int> { ["Pages"] = 0, ["Settings"] = 1, ["Presets"] = 2, ["Actions"] = 3, ["Documents"] = 4 };

        readonly MainWindow _win;
        readonly MainViewModel _vm;
        readonly Border _box = new Border();
        readonly TextBox _input = new TextBox { FontSize = 14, MinHeight = 34 };
        readonly StackPanel _results = new StackPanel();
        readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 380, Margin = new Thickness(6, 6, 6, 0) };
        List<PaletteItem> _index, _items = new List<PaletteItem>();
        readonly List<Border> _rows = new List<Border>();
        int _sel;

        public Palette(MainWindow win, MainViewModel vm) {
            _win = win; _vm = vm;
            Background = new SolidColorBrush(Color.FromArgb(150, 10, 8, 14));
            Visibility = Visibility.Collapsed;
            SetRowSpan(this, 99); Panel.SetZIndex(this, 1000);
            MouseDown += (s, e) => { if (e.OriginalSource == this) Close(); };
            _box.SetResourceReference(Border.BackgroundProperty, "B.Elevated"); _box.SetResourceReference(Border.BorderBrushProperty, "B.ControlBorder");
            _box.BorderThickness = new Thickness(1); _box.CornerRadius = new CornerRadius(10);
            _box.HorizontalAlignment = HorizontalAlignment.Center; _box.VerticalAlignment = VerticalAlignment.Top; _box.Margin = new Thickness(20, 70, 20, 20); _box.Padding = new Thickness(0, 0, 0, 8);
            _box.RenderTransformOrigin = new Point(0.5, 0); _box.RenderTransform = new ScaleTransform(1, 1);
            var sp = new StackPanel();
            var sr = new DockPanel { Margin = new Thickness(14, 10, 14, 8) };
            var si = new TextBlock { Text = "\uE721", FontSize = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            si.SetResourceReference(StyleProperty, "T.Icon"); si.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            DockPanel.SetDock(si, Dock.Left); sr.Children.Add(si);
            var hint = new TextBlock { Text = "Esc", VerticalAlignment = VerticalAlignment.Center }; hint.SetResourceReference(StyleProperty, "T.Muted");
            DockPanel.SetDock(hint, Dock.Right); sr.Children.Add(hint);
            _input.SetResourceReference(StyleProperty, "Input");
            System.Windows.Automation.AutomationProperties.SetName(_input, "Search pages, settings and tools");
            sr.Children.Add(_input);
            sp.Children.Add(sr);
            var div = new Border { Height = 1 }; div.SetResourceReference(Border.BackgroundProperty, "B.Border"); sp.Children.Add(div);
            _scroll.Content = _results; sp.Children.Add(_scroll);
            var foot = new TextBlock { Text = "Up and down to choose, Enter to open", FontSize = 11, Margin = new Thickness(14, 6, 14, 0) }; foot.SetResourceReference(StyleProperty, "T.Muted");
            sp.Children.Add(foot);
            _box.Child = sp; Children.Add(_box);
            _input.TextChanged += (s, e) => ShowResults();
            _input.PreviewKeyDown += (s, e) => {
                switch (e.Key) {
                    case Key.Escape: Close(); e.Handled = true; break;
                    case Key.Down: if (_items.Count > 0) Select((_sel + 1) % _items.Count); e.Handled = true; break;
                    case Key.Up: if (_items.Count > 0) Select((_sel - 1 + _items.Count) % _items.Count); e.Handled = true; break;
                    case Key.Return: if (_items.Count > 0) Invoke(_items[_sel]); e.Handled = true; break;
                }
            };
            Setups.ProfilesChanged += () => _index = null;   // profiles are part of the index
        }

        public bool IsOpen => Visibility == Visibility.Visible;
        public IReadOnlyList<PaletteItem> Items => _items;
        public string Query { get => _input.Text; set => _input.Text = value; }

        // ---------------------------------------------------------------- the index
        void Add(List<PaletteItem> list, string group, string title, string sub, string words, string kind, string target, SettingRow row = null) {
            var w = $"{title} {sub} {words}";
            foreach (var s in Synonyms) if (Regex.IsMatch(title, s[0])) w += " " + s[1];
            list.Add(new PaletteItem { Group = group, Title = title, Sub = sub, Words = w.ToLowerInvariant(), Kind = kind, Target = target, Row = row });
        }

        /// <summary>Every labelled setting row of a page: the rows written in XAML (found even in closed sections and hidden tabs)
        /// plus the rows made from lists once the page is laid out.</summary>
        static List<SettingRow> Rows(FrameworkElement page) {
            var found = new List<SettingRow>(); var seen = new HashSet<SettingRow>();
            void Logical(DependencyObject d) {
                if (d is SettingRow r && seen.Add(r)) found.Add(r);
                foreach (var c in LogicalTreeHelper.GetChildren(d)) if (c is DependencyObject o) Logical(o);
            }
            void Visual(DependencyObject d) {
                if (d is SettingRow r && seen.Add(r)) found.Add(r);
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) Visual(VisualTreeHelper.GetChild(d, i));
            }
            Logical(page);
            if (page.ActualWidth < 1) { page.Measure(new Size(1000, double.PositiveInfinity)); page.Arrange(new Rect(0, 0, 1000, page.DesiredSize.Height)); }
            Visual(page);
            return found;
        }

        public List<PaletteItem> Index() {
            if (_index != null) return _index;
            var list = new List<PaletteItem>();
            foreach (var n in _vm.Nav) Add(list, "Pages", n.Name, n.Locked ? "Coming soon" : "Page", "", "page", n.Name);
            // settings: build every page once and list its labelled rows. Home only repeats Gather and Movement settings,
            // so its rows are left out; the locked page is not built.
            foreach (var n in _vm.Nav) {
                if (n.Name == "Home" || n.Locked) continue;
                FrameworkElement view;
                try { view = _win.ViewFor(_vm.PageFor(n.Name)); } catch { continue; }
                var labels = new HashSet<string>();
                foreach (var r in Rows(view)) {
                    if (string.IsNullOrEmpty(r.Label) || !labels.Add(r.Label)) continue;
                    Add(list, "Settings", r.Label, n.Name + (string.IsNullOrEmpty(r.Help) ? "" : " · " + r.Help), "", "row", n.Name, r);
                }
            }
            var profiles = new Profiles(_vm.Context.Store);
            foreach (var p in Setups.Presets) Add(list, "Presets", "Load preset: " + p.Label, p.Help + " Loaded as unsaved changes.", "preset profile setup", "preset", p.Name);
            foreach (var p in profiles.All()) Add(list, "Presets", "Load profile: " + p.Name, $"Your profile, saved {p.Saved}. Loaded as unsaved changes.", "preset profile setup", "profile", p.Name);
#if PUBLIC
            var docs = new[] { "Release notes=docs\\public\\RELEASE_NOTES.md", "User guide=docs\\public\\USER_GUIDE.md", "Read me=README.md", "Licence=LICENSE", "Third-party notices=THIRD_PARTY_NOTICES.md" };
#else
            var docs = new[] { "Roadmap=docs\\private\\ROADMAP.md", "Finished work=docs\\private\\DONE.md", "Architecture=docs\\developer\\ARCHITECTURE.md", "Engine guide=docs\\developer\\ENGINE_GUIDE.md",
                "Development changelog=docs\\private\\DEVELOPMENT_CHANGELOG.md", "Release notes=docs\\public\\RELEASE_NOTES.md", "User guide=docs\\public\\USER_GUIDE.md", "Read me=README.md", "Licence=LICENSE", "Third-party notices=THIRD_PARTY_NOTICES.md" };
#endif
            foreach (var d in docs) { var a = d.Split('='); Add(list, "Documents", a[0], $"Open {a[1]} in Notepad", "docs documentation help", "doc", Path.Combine(Paths.Root, a[1])); }
            Add(list, "Actions", "Back up or restore settings", "Settings page (nothing runs until you press a button there)", "backup restore copy", "page", "Settings");
            Add(list, "Actions", "Pre-flight check", "Home page: what would stop the macro from starting", "checks ready problems preflight", "page", "Home");
            Add(list, "Actions", "Open the engine log", "debug_log.txt in Notepad", "logs log file errors", "log", null);
            Add(list, "Actions", "Open the settings folder", "engine\\settings in Explorer", "folder config files backups", "folder", null);
            return _index = list;
        }

        public List<PaletteItem> Search(string q) {
            var items = Index();
            q = (q ?? "").Trim().ToLowerInvariant();
            if (q == "") return items.Where(i => i.Group == "Pages").ToList();
            var words = Regex.Split(q, @"\s+");
            return items.Where(i => words.All(w => i.Words.Contains(w)))
                .Select(i => { var t = i.Title.ToLowerInvariant(); return (i, score: t == q ? 0 : t.StartsWith(q) ? 1 : t.Contains(q) ? 2 : 3); })
                .OrderBy(x => x.score).ThenBy(x => GroupOrder[x.i.Group]).ThenBy(x => x.i.Title, StringComparer.OrdinalIgnoreCase)
                .Take(40).Select(x => x.i).ToList();
        }

        // ---------------------------------------------------------------- the overlay
        void ShowResults() {
            _results.Children.Clear(); _rows.Clear();
            _items = Search(_input.Text);
            if (_items.Count == 0) {
                var e = new TextBlock { Text = $"Nothing found for '{_input.Text}'. Try a page name or words like hive, pattern, logs.", Margin = new Thickness(10), TextWrapping = TextWrapping.Wrap };
                e.SetResourceReference(StyleProperty, "T.Muted"); _results.Children.Add(e); return;
            }
            string last = null; int i = 0;
            foreach (var it in _items) {
                if (it.Group != last) {
                    var gh = new TextBlock { Text = it.Group.ToUpperInvariant(), Margin = new Thickness(10, last != null ? 10 : 4, 0, 4) }; gh.SetResourceReference(StyleProperty, "T.GroupLabel");
                    _results.Children.Add(gh); last = it.Group;
                }
                var row = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 6), Cursor = Cursors.Hand, Tag = i, Background = Brushes.Transparent };
                var rs = new StackPanel();
                var t = new TextBlock { Text = it.Title, FontWeight = FontWeights.SemiBold }; t.SetResourceReference(StyleProperty, "T.Body"); rs.Children.Add(t);
                if (!string.IsNullOrEmpty(it.Sub)) { var st = new TextBlock { Text = it.Sub, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap }; st.SetResourceReference(StyleProperty, "T.Muted"); rs.Children.Add(st); }
                row.Child = rs;
                row.MouseLeftButtonUp += (s, e) => Invoke(_items[(int)((Border)s).Tag]);
                row.MouseEnter += (s, e) => Select((int)((Border)s).Tag, false);
                _results.Children.Add(row); _rows.Add(row); i++;
            }
            Select(0);
        }

        void Select(int i, bool scroll = true) {
            for (int k = 0; k < _rows.Count; k++) {
                var r = _rows[k];
                // the chosen row: a raised background and a gold bar on the left (not colour alone: the bar is a shape)
                if (k == i) { r.SetResourceReference(Border.BackgroundProperty, "B.Selected"); r.SetResourceReference(Border.BorderBrushProperty, "B.Gold"); r.BorderThickness = new Thickness(3, 0, 0, 0); }
                else { r.Background = Brushes.Transparent; r.BorderThickness = new Thickness(0); }
            }
            _sel = i;
            if (scroll && _rows.Count > i) _rows[i].BringIntoView();
        }

        public void Open() {
            _box.Width = Math.Min(520, Math.Max(300, _win.ActualWidth - 80));
            _input.Text = "";
            ShowResults();
            Visibility = Visibility.Visible;
            var motion = Motion.Get(_vm.Context.Store);
            if (motion != "Off") {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                if (motion == "Full") {
                    var a = new DoubleAnimation(0.98, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                    _box.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a); _box.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
            }
            _input.Focus(); Keyboard.Focus(_input);
        }

        public void Close() {
            if (!IsOpen) return;
            if (Motion.Get(_vm.Context.Store) == "Off") { Visibility = Visibility.Collapsed; return; }
            var a = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(120));
            a.Completed += (s, e) => { Visibility = Visibility.Collapsed; BeginAnimation(OpacityProperty, null); };
            BeginAnimation(OpacityProperty, a);
        }

        public void Invoke(PaletteItem it) {
            Close();
            switch (it.Kind) {
                case "page": _vm.NavigateTo(it.Target); break;
                case "row": ShowRow(it.Target, it.Row); break;
                case "preset": { var pv = PresetsViewModel.For(_vm.Context); pv.Apply(pv.Card(it.Target)); break; }
                case "profile": Setups.Use(_vm.Context, new Profiles(_vm.Context.Store), "profile", it.Target); break;
                case "doc": if (File.Exists(it.Target)) Process.Start("notepad.exe", "\"" + it.Target + "\"")?.Dispose(); else _vm.Context.Toast("Not found: " + it.Target, "warn"); break;
                case "log": if (File.Exists(Paths.DebugLog)) Process.Start("notepad.exe", "\"" + Paths.DebugLog + "\"")?.Dispose(); else _vm.Context.Toast("There is no engine log yet.", "info"); break;
                case "folder": Process.Start("explorer.exe", "\"" + Path.Combine(Paths.Engine, "settings") + "\"")?.Dispose(); break;
            }
        }

        static IEnumerable<DependencyObject> Parents(DependencyObject d) {
            while (d != null) {
                yield return d;
                d = (d is Visual || d is System.Windows.Media.Media3D.Visual3D) ? (VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d)) : LogicalTreeHelper.GetParent(d);
            }
        }

        /// <summary>Go to a settings row: open its page, then any closed section or other tab it is in, then scroll to it.</summary>
        public void ShowRow(string page, SettingRow row) {
            _vm.NavigateTo(page);
            if (row == null) return;
            foreach (var p in Parents(row).OfType<Expander>()) p.IsExpanded = true;
            _win.UpdateLayout();
            if (!row.IsVisible) {
                // in a hidden tab: try the page's tabs until the row is shown
                var view = _win.ViewFor(_vm.PageFor(page));
                foreach (var strip in Find<TabStrip>(view)) {
                    foreach (var b in strip.Buttons) { b.IsChecked = true; _win.UpdateLayout(); if (row.IsVisible) break; }
                    if (row.IsVisible) break;
                }
            }
            _win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => {
                row.BringIntoView();
                // a short highlight so the eye finds it (none with motion off)
                if (Motion.Get(_vm.Context.Store) != "Off") {
                    var br = new SolidColorBrush(((SolidColorBrush)_win.FindResource("B.Selected")).Color);
                    row.Background = br;
                    br.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(1400)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                }
                foreach (var c in Find<Control>(row)) if (c.Focusable && c.IsVisible && c != row) { c.Focus(); break; }
            }));
        }

        static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject {
            var stack = new Stack<DependencyObject>(); stack.Push(root);
            var seen = new HashSet<DependencyObject>();
            while (stack.Count > 0) {
                var d = stack.Pop();
                if (!seen.Add(d)) continue;
                if (d is T t && d != root) yield return t;
                if (d is Visual) { int n = VisualTreeHelper.GetChildrenCount(d); for (int i = n - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i)); }
                foreach (var c in LogicalTreeHelper.GetChildren(d)) if (c is DependencyObject o) stack.Push(o);
            }
        }
    }
}
