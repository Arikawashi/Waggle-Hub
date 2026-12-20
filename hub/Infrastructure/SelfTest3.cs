// Self-test for step 3: Movement, Boost, Quests, Tasks, Gather, Home's quick settings and honey chart, and Ctrl+K.
// Everything works on the COPY of the settings; engine commands go to a fake; profiles are written only to a temporary
// folder (the real profiles folder is only read). Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WaggleHub.Controls;
using WaggleHub.Services;
using WaggleHub.ViewModels;
using WaggleHub.Views;

namespace WaggleHub {
    public static partial class SelfTest {
        static string Listing(string dir) => Directory.Exists(dir) ? string.Join("|", Directory.GetFiles(dir).Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks)) : "none";

        static void Step3(SettingsStore store, string tmp, Action<string, string> toast, Func<bool> isLocked, Action<bool> setLocked, string outDir) {
            var sent = new List<EngineCommand>();
            var ctx = new PageContext { Store = store, Toast = toast, State = () => new MacroState { State = isLocked() ? "Running" : "Stopped", Locked = isLocked(), Open = true },
                Send = c => { sent.Add(c); return true; }, RobloxOpen = () => false };
            var realProfiles = Path.Combine(Paths.Engine, @"settings\profiles");
            var profilesBefore = Listing(realProfiles);
            var hive = store.Get("Settings", "HiveSlot");

            // ---- Movement
            var mv = new MovementViewModel(ctx);
            var mview = new MovementView { DataContext = mv }; var mw = Host(mview);
            Check("Movement: hive slot shows the saved slot", FindAll<RadioButton>(mview.HiveSlot).FirstOrDefault(r => r.IsChecked == true)?.Content as string == hive, hive);
            var order0 = MovementViewModel.Order(store.Get("Settings", "priorityListNumeric"));
            mv.Move(0, 1);
            var order1 = MovementViewModel.Order(store.Get("Settings", "priorityListNumeric"));
            Check("Movement: moving a task swaps it with the next one", order1[0] == order0[1] && order1[1] == order0[0] && mv.TaskOrder[1].Moved && store.IsPending("Settings", "priorityListNumeric"));
            var since = new DateTime(2026, 12, 18, 12, 0, 0);
            var ok = MovementViewModel.ParseSpeed("30.5|2026-12-18 12:00:05", since);
            var buff = MovementViewModel.ParseSpeed("40|2026-12-18 12:00:05|buff", since);
            var fail = MovementViewModel.ParseSpeed("fail:menu not found|2026-12-18 12:00:05", since);
            var old = MovementViewModel.ParseSpeed("30|2026-12-18 11:59:00", since);
            Check("Movement: speed answers read (number, buff, fail, old)", ok.Ok && ok.Value == 30.5 && buff.Buff && !fail.Ok && fail.Text == "menu not found" && old == null);
            mv.ReadSpeedCommand.Execute(null);
            Check("Movement: reading the speed needs Roblox open (nothing sent)", sent.Count == 0);
            Save(mview, Path.Combine(outDir, "movement.png")); mw.Close();
            store.Discard();

            // ---- Boost
            var bv = new BoostViewModel(ctx);
            var bview = new BoostView { DataContext = bv }; var bw = Host(bview);
            bv.Hotbar[0].When.Value = "Gathering";
            Check("Boost: hotbar slot 2 writes HotbarWhile2", store.Get("Boost", "HotbarWhile2") == "Gathering" && store.IsPending("Boost", "HotbarWhile2"));
            var chip = bv.ChaserChips.First(c => c.Label == "Pine Tree");
            var was = chip.Setting.Value; chip.Setting.Value = was == "1" ? "0" : "1";
            Check("Boost: chaser chip writes PineTreeBoosterCheck", store.Get("Boost", "PineTreeBoosterCheck") == (was == "1" ? "0" : "1"));
            var hotDrop = FindAll<Dropdown>(bview.Hotbar).FirstOrDefault();
            Check("Boost: a dropdown in a list keeps its width (150)", hotDrop != null && Math.Abs(hotDrop.ActualWidth - 150) < 1, hotDrop?.ActualWidth.ToString(CultureInfo.InvariantCulture));
            foreach (var i in Enumerable.Range(1, 3)) store.Set("Boost", "FieldBooster" + i, "None");
            foreach (var i in Enumerable.Range(2, 6)) store.Set("Boost", "HotbarWhile" + i, "Never");
            store.Set("Boost", "AutoFieldBoostActive", "0"); store.Set("Gather", "FieldName1", "Pine Tree");
            Check("Boost: hint shown when nothing boosts the field", bv.NothingBoosts && bv.BoostHint.Contains("Blue Field Booster") && bview.BoostHint.Visibility == Visibility.Visible);
            bv.UseBoosterCommand.Execute(null);
            Check("Boost: one click sets Booster 1 to Blue (unsaved) and hides the hint", store.Get("Boost", "FieldBooster1") == "Blue" && store.IsPending("Boost", "FieldBooster1") && !bv.NothingBoosts);
            store.Set("Boost", "FieldBooster1", "None"); store.Set("Boost", "HotbarWhile3", "Gathering");
            Check("Boost: a hotbar item alone counts as a boost", !bv.NothingBoosts);
            Check("Boost: booster by field colour", BoostAdvice.BoosterFor("Rose") == "Red" && BoostAdvice.BoosterFor("Bamboo") == "Blue" && BoostAdvice.BoosterFor("Sunflower") == "Mountain");
            store.Discard();
            Save(bview, Path.Combine(outDir, "boost.png")); bw.Close();
            store.Discard();

            // ---- Quests
            var qv = new QuestsViewModel(ctx);
            store.Set("Quests", "PolarQuestProgress", "Lucky Flowers|Collect 2000 pollen: Complete|Kill 3 ladybugs: Incomplete");
            var polar = qv.Cards.First(c => c.Key == "Polar");
            Check("Quests: progress read as 1 of 2 tasks", polar.HasProgress && polar.DoneCount == 1 && polar.TaskCount == 2 && polar.Title == "Lucky Flowers");
            store.Set("Quests", "PolarQuestProgress", "Unknown");
            Check("Quests: 'Unknown' shows no progress", !polar.HasProgress);
            var qw = Host(new QuestsView { DataContext = qv }); Save((FrameworkElement)qw.Content, Path.Combine(outDir, "quests.png")); qw.Close();
            store.Discard();

            // ---- Tasks
            var tv = new TasksViewModel(ctx);
            var disp = tv.Groups.First(g => g.Title == "Dispensers");
            var before = disp.Count;
            var clock = disp.Items.First(i => i.Key == "ClockCheck");
            clock.On.Value = clock.On.Value == "1" ? "0" : "1";
            Check("Tasks: group count follows its switches", disp.Count != before && disp.Count.EndsWith(" of 8 on"), before + " -> " + disp.Count);
            long now = 1_800_000_000;
            store.Set("Collect", "LastKingBeetle", (now - 3600).ToString()); store.Set("Collect", "MonsterRespawnTime", "0");
            tv.UpdateBosses(now);
            var king = tv.Groups.First(g => g.HasBosses).Bosses[0];
            Check("Tasks: King Beetle next fight in 23h 00m", king.Next.Text == "in 23h 00m" && king.Respawn == "1d 0h", king.Next.Text + " / " + king.Respawn);
            store.Set("Collect", "MonsterRespawnTime", "50"); tv.UpdateBosses(now);
            Check("Tasks: respawn reduction shortens the timer", king.Respawn == "12h 00m" && king.Next.Text == "in 11h 00m", king.Respawn + " / " + king.Next.Text);
            store.Set("Collect", "LastKingBeetle", "1"); tv.UpdateBosses(now);
            Check("Tasks: never fought means Ready", king.Next.Text == "Ready" && king.Last == "not yet");
            store.Set("Planters", "PlanterName1", "Tacky"); store.Set("Planters", "PlanterField1", "Sunflower"); store.Set("Planters", "PlanterNectar1", "Satisfying");
            store.Set("Planters", "PlanterHarvestTime1", (now + 3725).ToString()); store.Set("Planters", "PlanterEstPercent1", "42.5");
            tv.UpdatePlanterTimers(now);
            var p1 = tv.PlanterTimers[0];
            Check("Tasks: planter timer", !p1.Empty && p1.LeftText == "Harvest in 1:02:05" && p1.Sub == "Sunflower · Satisfying" && p1.EstText == "Estimated nectar: 42%", p1.LeftText + " / " + p1.EstText);
            var stf = Path.Combine(tmp, "waggle_state.ini");
            File.WriteAllText(stf, "[PlannerNectar]\r\nComforting=55|10.4|70|Below its minimum: planting in Pine Tree|" + (now - 120) + "\r\nRefreshing=91|0|80|At or above its minimum: no planter needed|" + (now - 120) + "\r\n");
            store.Set("Planters", "n1priority", "Comforting"); store.Set("Planters", "n2priority", "Refreshing"); store.Set("Planters", "n3priority", "Motivating");
            tv.UpdatePlanner(stf, now);
            var pr = tv.PlannerRows;
            Check("Tasks: planter planner rows in priority order", pr.Count >= 3 && pr[0].Nectar == "Comforting" && pr[0].Level == "55%" && pr[0].Planted == "+10.4%" && pr[0].Below && pr[0].When == "2 min ago"
                && pr[1].Decision.StartsWith("At or above") && !pr[1].Below && pr[2].Decision == "Not checked yet", string.Join("; ", pr.Select(r => r.Nectar + " " + r.Level + " " + r.When)));
            store.Set("Planters", "nPreset", "Custom");
            var n1 = store.Get("Planters", "n1priority"); var n2 = store.Get("Planters", "n2priority");
            tv.MoveNectar(1, 1);
            Check("Tasks: nectar move swaps priority and minimum", store.Get("Planters", "n1priority") == n2 && store.Get("Planters", "n2priority") == n1);
            var tview = new TasksView { DataContext = tv }; var tw = Host(tview);
            foreach (var ex in FindAll<Expander>(tview)) ex.IsExpanded = true;
            tw.UpdateLayout();
            Save(tview, Path.Combine(outDir, "tasks.png"));
            store.Set("Planters", "PlanterMode", "1"); tv.Tab = "Planters"; tw.UpdateLayout();
            Check("Tasks: Planters tab shows the planters", tview.Planters.IsVisible && !tview.Groups.IsVisible);
            Check("Tasks: manual slot counts its cycles", tv.ManualSlots[0].Summary.EndsWith("cycle(s) set"));
            Save(tview, Path.Combine(outDir, "planters-manual.png"));
            store.Set("Planters", "PlanterMode", "2"); tw.UpdateLayout();
            Save(tview, Path.Combine(outDir, "planters-auto.png"));
            var sb = FindAll<SliderBox>(tview.Nectars).FirstOrDefault();
            var sbText = sb == null ? null : FindAll<TextBlock>(sb).Last().Text;
            Check("Tasks: nectar minimum shows its % sign", sbText != null && sbText.EndsWith("%"), sbText);
            tw.Close();
            store.Discard();

            // ---- Gather
            var gv = new GatherViewModel(ctx);
            var gview = new GatherView { DataContext = gv }; var gw = Host(gview);
            gv.Tab = "2"; gw.UpdateLayout(); gv.Tab = "3"; gw.UpdateLayout(); gv.Tab = "1"; gw.UpdateLayout();
            Check("Gather: switching field tabs changes nothing", store.PendingCount == 0, store.PendingCount + " changes");
            gv.LoadPreset("PineTree");
            Check("Gather: preset loads Pine Tree, walking home, as unsaved changes", store.Get("Gather", "FieldName1") == "Pine Tree" && store.Get("Gather", "FieldReturnType1") == "Walk"
                && store.Get("Gather", "FieldName2") == "None" && store.Get("Gather", "FieldPattern1") == FieldData.Defaults["Pine Tree"]["pattern"]);
            Check("Gather: a preset never touches the hive slot", store.Get("Settings", "HiveSlot") == hive && !store.IsPending("Settings", "HiveSlot"));
            store.Discard();
            setLocked(true); gv.LoadPreset("Quests"); setLocked(false);
            Check("Gather: presets refused while the macro runs", store.PendingCount == 0);
            store.Set("Gather", "FieldName2", "Sunflower"); store.Set("Gather", "FieldReturnType2", "Walk");
            Check("Gather: the order sentence", gv.RotationText.StartsWith("Gathers ") && gv.RotationText.Contains("; then Sunflower for ") && gv.RotationText.EndsWith("then starts again with field 1."), gv.RotationText);
            Check("Gather: field 2 is greyed out only when None", gv.Fields[1].IsOn && !new FieldPanel(store, 3) { }.IsOn == (store.Get("Gather", "FieldName3") == "None"));
            gv.Recommended(2);
            Check("Gather: recommended setup for field 2", store.Get("Gather", "FieldPattern2") == FieldData.Defaults["Sunflower"]["pattern"]);
            var pts = FieldPreview.PatternPoints("Lines", "M", 3);
            Check("Gather: pattern preview points", pts.Count == 14 && FieldPreview.PatternPoints("Stationary", "M", 3).Count == 0 && FieldPreview.PatternPoints("CornerXSnake", "M", 3).Count == 16);
            gv.Tab = "2"; gw.UpdateLayout();
            Save(gview, Path.Combine(outDir, "gather.png"));
            gw.Close();
            store.Discard();
            // pattern results from a made-up log and honey history
            var lines = new[] { "[12/18][10:00:00] Begin: Macro", "[12/18][10:01:00] Gathering: Pine Tree - Limit 10:00 - CornerXSnake - M - Upper Left 7",
                                "[12/18][10:16:00] Gathering: Pine Tree - Limit 10:00 - CornerXSnake - M - Upper Left 7", "[12/18][10:31:00] Gathering: Pine Tree - Limit 10:00 - Lines - L - Upper Left 7",
                                "[12/18][10:46:00] Gathering: Pine Tree - Limit 10:00 - Lines - L - Upper Left 7" };
            var trips = HoneyStats.Trips(lines, new DateTime(2026, 12, 18, 12, 0, 0));
            var samples = new List<HoneySample>();
            for (int i = 0; i <= 10; i++) samples.Add(new HoneySample { Time = new DateTime(2026, 12, 18, 10, 0, 0).AddMinutes(5 * i), Value = 1_000_000 + i * 10_000 });
            var res = HoneyStats.Patterns(trips, samples);
            Check("Gather: pattern results per field, pattern and size", trips.Count == 3 && res.Count == 2 && res.Sum(r => r.Trips) == 3 && Math.Abs(res.First(r => r.Pattern == "CornerXSnake").PerHour - 120000) < 1,
                string.Join("; ", res.Select(r => $"{r.Pattern} {r.Size} {r.Trips} {r.PerHour:0}")));
            Check("Gather: honey numbers written short", HoneyStats.Big(1234) == "1.2K" && HoneyStats.Big(2_500_000_000) == "2.5B" && HoneyStats.Big(999) == "999");

            // ---- profiles, in a temporary folder
            var prof = new Profiles(store, Path.Combine(tmp, "profiles"));
            store.Set("Gather", "FieldUntilMins1", "17");
            prof.Write("Test setup");
            var saved = prof.Find("Test setup");
            Check("Profiles: saved with the unsaved changes", saved != null && saved.Values["Gather|FieldUntilMins1"] == "17");
            Check("Profiles: never hold hive slot, speed, hotkeys, links or Discord", !saved.Values.Keys.Any(k => k.EndsWith("|HiveSlot") || k.EndsWith("|MoveSpeedNum") || k.EndsWith("Hotkey") || k.StartsWith("Status|") || k.EndsWith("|PrivServer")));
            store.Discard();
            int changed = prof.Use(saved);
            Check("Profiles: loading fills the unsaved changes", changed >= 1 && store.Get("Gather", "FieldUntilMins1") == "17");
            store.Discard();
            prof.Rename(saved, "Renamed setup");
            var copy = prof.Copy(prof.Find("Renamed setup"));
            Check("Profiles: rename and copy", prof.Find("Test setup") == null && prof.Find("Renamed setup") != null && copy == "Renamed setup (copy)" && prof.All().Count == 2);
            Check("Profiles: the real profiles folder is untouched", Listing(realProfiles) == profilesBefore);

            // ---- Home: quick settings and the honey chart
            var qs = new QuickSettingsViewModel(ctx, n => { });
            qs.Slot = "2"; qs.Slot = "3"; qs.Slot = "1";
            Check("Home: switching the edited field changes nothing", store.PendingCount == 0);
            qs.Current.Mins.Value = "12";
            Check("Home: quick settings are the same settings as Gather", store.Get("Gather", "FieldUntilMins1") == "12" && new FieldPanel(store, 1).Mins.Value == "12");
            store.Discard();
            qs.StopAfter = "4";
            Check("Home: auto-stop saved at once, outside Save / Discard", new IniFile(store.PathOf("Launcher")).Get("Launcher", "StopAfterHours") == "4" && store.PendingCount == 0);
            qs.StopAfter = "0";
            var hist = Path.Combine(tmp, "honey.csv");
            var t0 = new DateTime(2026, 12, 18, 9, 0, 0);
            File.WriteAllLines(hist, Enumerable.Range(0, 12).Select(i => $"{t0.AddMinutes(5 * i):yyyy-MM-dd HH:mm},{2_000_000 + i * 50_000}")
                .Concat(new[] { $"{t0.AddMinutes(60):yyyy-MM-dd HH:mm},9999999999" }));   // one misread at the end
            var hc = new HoneyChartViewModel(() => "Stopped", hist);
            hc.Update(true, new DateTime(2026, 12, 18, 10, 0, 0));
            Check("Home: honey chart shows the last 14 days when stopped", hc.Mode == "Days" && hc.Bars.Count == 14 && Math.Abs(hc.Bars[13].Value - 550_000) < 1, hc.Bars[13].Value.ToString(CultureInfo.InvariantCulture));
            hc.PickCommand.Execute("Session");
            Check("Home: honey chart session line", hc.IsLine && hc.Points.Count >= 3 && hc.Summary.StartsWith("This session (from 09:00)"), hc.Summary);
            Check("Home: a sudden misread does not count", hc.Points.Last().Earned < 1_000_000);

            // ---- Ctrl+K search (a window on the copy)
            var vm = new MainViewModel(store);
            store.IsLocked = isLocked; store.EngineOpen = () => false; store.RestartEngine = () => { };
            var win = new MainWindow { DataContext = vm, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false };
            win.Show(); win.UpdateLayout();
            var idx = win.Palette.Index();
            Check("Search: settings from every page are indexed", new[] { "Hive slot", "Movement speed", "Webhook URL", "Pattern size", "Booster 1", "Planter mode", "Harvest every (hours)" }.All(l => idx.Any(i => i.Kind == "row" && i.Title == l)),
                idx.Count(i => i.Kind == "row") + " rows");
            var hits = win.Palette.Search("hive");
            Check("Search: 'hive' lists the hive settings first", string.Join(",", hits.Where(h => h.Group == "Settings").Take(2).Select(h => h.Title)) == "Hive claim method,Hive slot", string.Join(", ", hits.Take(5).Select(h => h.Group + ":" + h.Title)));
            Check("Search: synonyms work ('notifications' finds Discord settings)", win.Palette.Search("notifications").Any(h => h.Sub.StartsWith("Discord")));
            var harvest = idx.First(i => i.Title == "Harvest every (hours)");
            win.Palette.ShowRow(harvest.Target, harvest.Row);
            win.UpdateLayout();
            var tasksVm = (TasksViewModel)vm.PageFor("Tasks");
            Check("Search: a setting on a hidden tab opens that tab", vm.CurrentPage == tasksVm && tasksVm.Tab == "Planters");
            win.Palette.Open(); win.Palette.Query = "about";
            Check("Search: the overlay lists results", win.Palette.IsOpen && win.Palette.Items.Count > 0 && win.Palette.Items[0].Title == "About");
            win.Palette.Invoke(win.Palette.Items[0]);
            Check("Search: Enter on a page opens it", vm.CurrentPage is AboutViewModel);
            win.Close();
            Check("Nothing was sent to the engine", sent.Count == 0);
            Check("The hive slot is still " + hive, store.Get("Settings", "HiveSlot") == hive && new IniFile(Paths.Config).Get("Settings", "HiveSlot") == hive);
            store.Discard();
        }
    }
}
