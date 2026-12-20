// --selftest <folder>: checks the settings store, the shared controls and kept pages against a COPY of the settings.
// The real wh_config.ini is only read, and is compared byte for byte before and after. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WaggleHub.Controls;
using WaggleHub.Services;
using WaggleHub.ViewModels;
using WaggleHub.Views;

namespace WaggleHub {
    public static partial class SelfTest {
        static readonly List<string> Lines = new List<string>();
        static int _fails;

        static void Check(string name, bool ok, string detail = "") {
            Lines.Add((ok ? "ok    " : "FAIL  ") + name + (detail != "" ? "  (" + detail + ")" : ""));
            if (!ok) _fails++;
        }

        static string Hash(string path) {
            if (!File.Exists(path)) return "missing";
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        public static void Run(string outDir) {
            Directory.CreateDirectory(outDir);
            var realHash = Hash(Paths.Config);
            try { Body(outDir); }
            catch (Exception ex) { Check("no crash", false, ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); }
            Check("real wh_config.ini unchanged (byte for byte)", Hash(Paths.Config) == realHash);
            Lines.Add(_fails == 0 ? "PASSED" : _fails + " FAILED");
            File.WriteAllLines(Path.Combine(outDir, "selftest.txt"), Lines);
            Application.Current.Shutdown(_fails);
        }

        static void Body(string outDir) {
            // ---- a copy of the user's settings to work on
            var tmp = Path.Combine(Path.GetTempPath(), "WaggleHubSelfTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var main = Path.Combine(tmp, "wh_config.ini");
            File.Copy(Paths.Config, main);
            var store = new SettingsStore(main, Path.Combine(tmp, "manual_planters.ini"), Path.Combine(tmp, "walkback_stats.ini"), Path.Combine(tmp, "launcher.ini"));
            int defaults = store.LoadDefaults(Paths.EngineScript);
            SettingsStore.Current = store;
            Check("engine defaults read from waggle_engine.ahk", defaults > 200, defaults + " defaults");
            var ini = new IniFile(main);

            // ---- reading: the values the pages show
            foreach (var k in new[] { "Settings|HiveSlot", "Settings|MoveSpeedNum", "Gather|FieldName1", "Gather|FieldPattern1", "Gather|FieldReturnType1", "Boost|StickerStackTimer" }) {
                var p = k.Split('|');
                Check($"read {p[0]}.{p[1]}", store.Get(p[0], p[1]) == ini.Get(p[0], p[1]), store.Get(p[0], p[1]));
            }
            var before = File.ReadAllLines(main);
            File.WriteAllLines(main, before.Where(l => !l.StartsWith("StickerStackTimer=")));
            Check("missing key shows the engine default", store.Get("Boost", "StickerStackTimer") == (store.Default("Boost", "StickerStackTimer") ?? ""), store.Get("Boost", "StickerStackTimer") + " / default " + store.Default("Boost", "StickerStackTimer"));
            File.WriteAllLines(main, before);   // put it back

            // ---- unsaved changes
            var timer = store.Get("Boost", "StickerStackTimer");
            store.Set("Boost", "StickerStackTimer", timer);
            Check("setting the saved value is not a change", store.PendingCount == 0);
            store.Set("Boost", "StickerStackTimer", "1260");
            Check("a different value is one unsaved change", store.PendingCount == 1 && store.Get("Boost", "StickerStackTimer") == "1260");
            store.Set("Boost", "StickerStackTimer", timer);
            Check("changing it back removes the change", store.PendingCount == 0);

            // ---- never written while the macro runs
            bool locked = true, open = false, restarted = false;
            store.IsLocked = () => locked; store.EngineOpen = () => open; store.RestartEngine = () => restarted = true;
            var h0 = Hash(main);
            store.Set("Boost", "StickerStackTimer", "1320");
            Check("save refused while the macro runs", !store.Save(out var why) && why.Contains("Stop the macro") && Hash(main) == h0 && store.PendingCount == 1);

            // ---- saving writes only the changed keys, in the same file format
            locked = false; open = true;
            store.Set("Gather", "FieldUntilMins1", (store.GetNumber("Gather", "FieldUntilMins1") + 1).ToString());
            var linesBefore = File.ReadAllLines(main);
            Check("save works when stopped", store.Save(out var msg) && msg.StartsWith("Saved 2 changes"), msg);
            var linesAfter = File.ReadAllLines(main);
            var changed = linesBefore.Zip(linesAfter, (a, b) => a == b ? null : b).Where(x => x != null).ToList();
            Check("only the 2 changed lines differ in the file", linesBefore.Length == linesAfter.Length && changed.Count == 2, string.Join(", ", changed));
            Check("saved values read back", ini.Get("Boost", "StickerStackTimer") == "1320" && store.PendingCount == 0);
            Check("engine restarted after a save (it was open)", restarted);
            Check("HiveSlot and FieldReturnType1 untouched", ini.Get("Settings", "HiveSlot") == new IniFile(Paths.Config).Get("Settings", "HiveSlot") && ini.Get("Gather", "FieldReturnType1") == new IniFile(Paths.Config).Get("Gather", "FieldReturnType1"));

            // ---- discard and changes made on disk by the engine
            store.Set("Boost", "StickerStackTimer", "2000"); store.Discard();
            Check("discard drops unsaved changes", store.PendingCount == 0 && store.Get("Boost", "StickerStackTimer") == "1320");
            var s = store.For("Boost", "StickerStackTimer"); int notified = 0;
            s.PropertyChanged += (o, e) => { if (e.PropertyName == "Value") notified++; };
            ini.Write("Boost", "StickerStackTimer", "1500"); File.SetLastWriteTimeUtc(main, DateTime.UtcNow.AddSeconds(5));
            Check("changes the engine writes are picked up", store.SyncFromDisk() && notified > 0 && s.Value == "1500");

            // ---- shared controls (bound with {c:Setting ...})
            var g = new ControlsGallery();
            var w = new Window { Content = g, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None };
            w.Show(); w.UpdateLayout();
            g.Timer.Type("999999");
            Check("number box keeps values within Max", store.Get("Boost", "StickerStackTimer") == "86400" && store.PendingCount == 1);
            g.Timer.Type("abc");
            Check("number box ignores text that is not a number", store.Get("Boost", "StickerStackTimer") == "86400");
            g.Timer.Type("1001");
            Check("whole numbers when the step is 1 or more", store.Get("Boost", "StickerStackTimer") == "1001");
            w.UpdateLayout();
            Check("two controls on one setting stay the same", g.Timer2.Value == "1001");
            var tog = store.Get("Boost", "StickerStackCheck");
            g.Toggle.IsChecked = tog != "1";
            Check("toggle writes 1 / 0", store.Get("Boost", "StickerStackCheck") == (tog == "1" ? "0" : "1"));
            g.Chip.IsChecked = !(g.Chip.IsChecked == true);
            Check("chip writes 1 / 0", store.Get("Boost", "StickerStackHive") == (g.Chip.IsChecked == true ? "1" : "0"));
            store.Set("Boost", "StickerStackItem", "SomethingNew"); w.UpdateLayout();
            Check("dropdown keeps an unknown value visible", (g.Use.SelectedItem as ComboBoxItem)?.Content as string == "SomethingNew");
            g.Use.SelectedIndex = 1;
            Check("dropdown writes the chosen value", store.Get("Boost", "StickerStackItem") == "Sticker");
            store.Set("Boost", "StickerStackMode", "1"); w.UpdateLayout();
            var seg = FindAll<RadioButton>(g.Timing).ToList();
            Check("segmented shows the setting", seg.Count == 2 && seg[1].IsChecked == true && seg[0].IsChecked != true);
            seg[0].IsChecked = true;
            Check("segmented writes the chosen value", store.Get("Boost", "StickerStackMode") == "0");
            w.UpdateLayout();
            Save(g, Path.Combine(outDir, "controls.png"));
            store.Discard(); w.UpdateLayout();
            Check("discard puts every control back", g.Timer.Value == "1500" && g.Timer2.Value == "1500" && store.PendingCount == 0);
            w.Close();

            // ---- pages are built once and kept
            var vm = new MainViewModel(store);
            var mw = new MainWindow { DataContext = vm, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false };
            mw.Show();
            var home1 = mw.ViewFor(vm.CurrentPage);
            vm.NavigateTo("Gather"); vm.NavigateTo("Home");
            Check("Home view kept after visiting another page", ReferenceEquals(mw.ViewFor(vm.CurrentPage), home1) && ReferenceEquals(((ContentControl)mw.FindName("PageHost")).Content, home1));
            vm.NavigateTo("Gather");
            var gather1 = mw.ViewFor(vm.CurrentPage); vm.NavigateTo("About"); vm.NavigateTo("Gather");
            Check("other pages kept too", ReferenceEquals(mw.ViewFor(vm.CurrentPage), gather1));
            Check("Home and About are never locked", !vm.PageLocked);
            mw.Close();

            // ---- step 2 pages. MainViewModel wired the store to the real engine: put the fakes back first
            locked = false; open = false; restarted = false;
            store.IsLocked = () => locked; store.EngineOpen = () => open; store.RestartEngine = () => restarted = true;
            var toasts = new List<string>();
            Action<string, string> toast = (t, k) => toasts.Add(k + ": " + t);
            Step2(store, tmp, toast, () => locked, l => locked = l, outDir);
            Step3(store, tmp, toast, () => locked, l => locked = l, outDir);
            Step4(store, tmp, toast, () => locked, l => locked = l, outDir);
            Step5(store, tmp, toast, () => locked, l => locked = l, outDir);
            store.IsLocked = () => locked; store.EngineOpen = () => open; store.RestartEngine = () => restarted = true;

            // ---- window position memory
            var lini = new IniFile(store.PathOf("Launcher"));
            var mw2 = new MainWindow { DataContext = vm, Width = 1000, Height = 700, Left = 120, Top = 80 };
            mw2.SavePlacement(lini);
            var mw3 = new MainWindow { DataContext = vm };
            mw3.RestorePlacement(lini);
            Check("window position saved and restored", mw3.Left == 120 && mw3.Top == 80 && mw3.Width == 1000 && mw3.Height == 700, $"{mw3.Left},{mw3.Top} {mw3.Width}x{mw3.Height}");

            try { Directory.Delete(tmp, true); } catch (IOException) { }
        }

        static Window Host(FrameworkElement content, double width = 1000) {
            content.Width = width;
            var w = new Window { Content = content, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, Background = (Brush)Application.Current.FindResource("B.Bg") };
            w.Show(); w.UpdateLayout();
            if (content.ActualWidth < 1) Lines.Add("note  test window did not lay out " + content.GetType().Name);
            return w;
        }

        static void Step2(SettingsStore store, string tmp, Action<string, string> toast, Func<bool> isLocked, Action<bool> setLocked, string outDir) {
            // ---- About: the same counts as DONE.md and ROADMAP.md
            var about = new AboutViewModel(toast);
            int doneLines = File.ReadAllLines(ProjectDocs.DonePath).Count(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\s*-\s+\*\*"));
            int doneShown = about.Done.Sum(a => a.Rows.Count);
            Check("About: every finished item from DONE.md", doneShown == doneLines && doneLines > 0, doneShown + " of " + doneLines);
            int openLines = File.ReadAllLines(ProjectDocs.RoadmapPath).Count(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\s*[-*]\s+\[( |x)\]\s+"));
            int roadShown = about.Roadmap.Sum(a => a.Rows.Count);
            Check("About: every roadmap item from ROADMAP.md", roadShown == openLines && openLines > 0, roadShown + " of " + openLines);
            Check("About: three headline features, creator links", about.Headlines.Count == 3 && about.Links.Count == 3 && about.Links.All(l => l.Url.StartsWith("https://")));
            var aw = Host(new AboutView { DataContext = about });
            Save((FrameworkElement)aw.Content, Path.Combine(outDir, "about.png"));
            aw.Close();

            // ---- Settings page controls
            var svm = new SettingsViewModel(store, toast, isLocked);
            var sv = new SettingsView { DataContext = svm };
            var sw = Host(sv);
            var startKey = store.Get("Settings", "StartHotkey");
            sv.StartKey.SelectedIndex = 4;
            Check("Settings: hotkey dropdown is an unsaved change", store.Get("Settings", "StartHotkey") == "F5" && store.IsPending("Settings", "StartHotkey"));
            sv.PrivServer.Text = "https://www.roblox.com/test";
            Check("Settings: text box writes as you type", store.Get("Settings", "PrivServer") == "https://www.roblox.com/test" && store.IsPending("Settings", "PrivServer"));
            store.Set("Settings", "ReconnectInterval", ""); sw.UpdateLayout();
            Check("Settings: empty reconnect interval shows Off", (sv.Interval.SelectedItem as ComboBoxItem)?.Content as string == "Off");
            sv.Interval.SelectedIndex = 3;
            Check("Settings: reconnect interval writes the hours", store.Get("Settings", "ReconnectInterval") == "3");
            sv.Hour.Type("");
            Check("Settings: hour can be left empty", store.Get("Settings", "ReconnectHour") == "");
            sv.Hour.Type("30");
            Check("Settings: hour kept within 0 to 23", store.Get("Settings", "ReconnectHour") == "23", store.Get("Settings", "ReconnectHour"));
            int pend = store.PendingCount;
            var off = FindAll<RadioButton>(sv.Motion).FirstOrDefault(r => (r.Content as string) == "Off");
            if (off != null) off.IsChecked = true;
            Check("Settings: Motion saved right away, outside Save / Discard", off != null && new IniFile(store.PathOf("Launcher")).Get("Launcher", "Motion") == "Off" && store.PendingCount == pend);
            Motion.Set(store, "Full"); Motion.Forget();
            Save(sv, Path.Combine(outDir, "settings.png"));
            store.Discard(); sw.UpdateLayout();
            Check("Settings: discard puts the hotkey back", store.Get("Settings", "StartHotkey") == startKey && (sv.StartKey.SelectedItem as ComboBoxItem)?.Tag as string == startKey);
            sw.Close();

            // ---- back up and restore, on a made-up settings folder
            var sdir = Path.Combine(tmp, "settings"); Directory.CreateDirectory(Path.Combine(sdir, "sub")); Directory.CreateDirectory(Path.Combine(sdir, "offsetcheck"));
            File.WriteAllText(Path.Combine(sdir, "wh_config.ini"), "[Settings]\r\nHiveSlot=5\r\n");
            File.WriteAllText(Path.Combine(sdir, @"sub\x.txt"), "x");
            File.WriteAllText(Path.Combine(sdir, @"offsetcheck\a.png"), "a");
            var zip = Path.Combine(tmp, "backup.zip");
            SettingsBackup.Backup(sdir, zip);
            using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) {
                var names = z.Entries.Select(e => e.FullName.Replace('\\', '/')).ToList();
                Check("Backup: settings in, offsetcheck left out", names.Contains("wh_config.ini") && names.Contains("sub/x.txt") && !names.Any(n => n.StartsWith("offsetcheck")), string.Join(" ", names));
            }
            File.WriteAllText(Path.Combine(sdir, "wh_config.ini"), "[Settings]\r\nHiveSlot=1\r\n");
            var safe = Path.Combine(tmp, @"automation\safe.zip");
            SettingsBackup.Restore(sdir, zip, safe);
            Check("Restore: settings back, a safety copy made first", File.ReadAllText(Path.Combine(sdir, "wh_config.ini")).Contains("HiveSlot=5") && File.Exists(safe));
            var bad = Path.Combine(tmp, "bad.zip");
            using (var z = System.IO.Compression.ZipFile.Open(bad, System.IO.Compression.ZipArchiveMode.Create)) {
                using (var sw2 = new StreamWriter(z.CreateEntry("notes.txt").Open())) sw2.Write("n");
            }
            bool refused = false;
            try { SettingsBackup.Restore(sdir, bad, Path.Combine(tmp, @"automation\safe2.zip")); } catch (InvalidDataException) { refused = true; }
            Check("Restore: a zip without wh_config.ini is refused", refused && !File.Exists(Path.Combine(sdir, "notes.txt")));
            var evil = Path.Combine(tmp, "evil.zip");
            using (var z = System.IO.Compression.ZipFile.Open(evil, System.IO.Compression.ZipArchiveMode.Create)) {
                using (var w1 = new StreamWriter(z.CreateEntry("wh_config.ini").Open())) w1.Write("[Settings]");
                using (var w2 = new StreamWriter(z.CreateEntry("../outside.txt").Open())) w2.Write("x");
            }
            SettingsBackup.Restore(sdir, evil, Path.Combine(tmp, @"automation\safe3.zip"));
            Check("Restore: never writes outside the settings folder", !File.Exists(Path.Combine(tmp, "outside.txt")));

            // ---- Discord: no request is sent to Discord in this test
            Check("Discord: webhook links found and tidied", DiscordClient.WebhookFrom("see https://canary.discord.com/api/v10/webhooks/123/abc-DEF_9 ok") == "https://discord.com/api/webhooks/123/abc-DEF_9"
                && DiscordClient.WebhookFrom("https://example.com/api/webhooks/1/2") == null);
            var js = DiscordClient.ToJson(new Dictionary<string, object> { ["content"] = "a \"b\"\nc", ["n"] = 5, ["e"] = new object[] { true } });
            Check("Discord: messages written as valid JSON", js == "{\"content\":\"a \\\"b\\\"\\nc\",\"n\":5,\"e\":[true]}", js);
            var ans = DiscordClient.TopStrings("{\"type\":1,\"id\":\"9\",\"name\":\"Waggle \\\"Hub\\\"\",\"channel_id\":\"77\"}");
            Check("Discord: webhook name and channel read from the answer", (string)ans["name"] == "Waggle \"Hub\"" && (string)ans["channel_id"] == "77");

            var dvm = new DiscordViewModel(store, toast, isLocked);
            var hook = "https://discord.com/api/webhooks/1/selftest";
            store.Set("Status", "DiscordMode", "0"); store.Set("Status", "Webhook", ""); store.Set("Status", "DiscordCheck", "0");
            Check("Discord: not connected", dvm.Status.Text == "Not connected" && dvm.ShowSteps);
            store.Set("Status", "Webhook", hook);
            Check("Discord: webhook saved but off", dvm.Status.Text == "Turned off");
            store.Set("Status", "DiscordCheck", "1");
            Check("Discord: connected", dvm.Status.Text == "Connected" && !dvm.ShowSteps && dvm.ConnectText == "Connect another channel");
            store.Set("Status", "DiscordMode", "1");
            Check("Discord: bot mode", dvm.Status.Text == "Bot mode" && !dvm.WebhookMode);
            store.Set("Status", "commandPrefix", "!");
            Check("Discord: phone commands use the prefix", dvm.PhoneCommands[0].Code == "!start" && dvm.PhoneCommands.Count == 9);
            var dv = new DiscordView { DataContext = dvm };
            var dw = Host(dv);
            Check("Discord: webhook hidden until the eye is pressed", !dv.Webhook.Revealed && dv.Webhook.Value == hook);
            Save(dv, Path.Combine(outDir, "discord.png"));
            dw.Close();
            store.Discard();

            // connect / disconnect write their keys at once, never while the macro runs
            setLocked(true);
            Check("Discord: nothing written while the macro runs", !store.WriteNow("Status", "Webhook", hook, "Main", out var wm) && wm.Contains("Stop the macro"));
            dvm.DisconnectCommand.Execute(null);
            Check("Discord: disconnect refused while the macro runs", new IniFile(store.PathOf("Main")).Get("Status", "Webhook") == new IniFile(Paths.Config).Get("Status", "Webhook"));
            setLocked(false);
            store.Set("Status", "commandPrefix", "#");
            store.WriteNow("Status", "Webhook", hook, "Main", out _);
            Check("Discord: writing a key now keeps other unsaved changes", new IniFile(store.PathOf("Main")).Get("Status", "Webhook") == hook && store.IsPending("Status", "commandPrefix"));
            dvm.DisconnectCommand.Execute(null);
            var mi = new IniFile(store.PathOf("Main"));
            Check("Discord: disconnect clears the webhook", mi.Get("Status", "Webhook") == "" && mi.Get("Status", "DiscordCheck") == "0" && new IniFile(store.PathOf("Launcher")).Get("Discord", "WebhookName") == "");
            store.Discard();
        }

        static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++) {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is T t) yield return t;
                foreach (var d in FindAll<T>(c)) yield return d;
            }
        }

        static void Save(FrameworkElement root, string file) {
            if (root.ActualWidth < 1 || root.ActualHeight < 1) {   // not laid out by its window: lay it out at 1000 px wide
                root.Measure(new Size(1000, double.PositiveInfinity));
                root.Arrange(new Rect(0, 0, 1000, root.DesiredSize.Height));
                root.UpdateLayout();
                Lines.Add($"note  {Path.GetFileName(file)} laid out by hand ({root.ActualWidth}x{root.ActualHeight})");
            }
            var rtb = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(file)) enc.Save(fs);
        }
    }
}
