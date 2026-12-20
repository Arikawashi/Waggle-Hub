// Self-test for step 4: Tools, the phone page server, both watchdogs, Waggle AI's coming-soon message, the remembered
// page and what closing does to the engine. All on the COPY of the settings, with fakes for the engine, Roblox and the
// tools; the Startup shortcut is tried only as a file in the temporary folder. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using WaggleHub.Services;
using WaggleHub.ViewModels;
using WaggleHub.Views;

namespace WaggleHub {
    public static partial class SelfTest {
        static void Pump(Task t, int ms = 5000) {   // let the UI thread run (the server answers on a timer) until t is done
            var frame = new DispatcherFrame();
            t.ContinueWith(_ => frame.Continue = false);
            var stop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; stop.Tick += (s, e) => { frame.Continue = false; stop.Stop(); }; stop.Start();
            Dispatcher.PushFrame(frame); stop.Stop();
        }

        static void Step4(SettingsStore store, string tmp, Action<string, string> toast, Func<bool> isLocked, Action<bool> setLocked, string outDir) {
            var toasts = new List<string>();
            Action<string, string> note = (t, k) => { toasts.Add(k + ": " + t); toast(t, k); };
            var state = new MacroState { State = "Stopped", Open = true };
            var tools = new List<string>();
            var ctx = new PageContext { Store = store, Toast = note, State = () => state, Send = c => true, RobloxOpen = () => false };
            var lini = new IniFile(store.PathOf("Launcher"));
            var startupBefore = StartupShortcut.Exists;

            // ---- Tools page (preferences saved at once, outside Save / Discard)
            int restarts = 0;
            var remote = new RemoteServer(store, () => state, n => { });
            var tv = new ToolsViewModel(ctx, remote, () => restarts++, (script, args, w) => { tools.Add(Path.GetFileName(script)); return null; });
            tv.AutoStartMacro = true; tv.Watchdog = false; tv.GameWatchdog = false;
            Check("Tools: preferences saved at once in launcher.ini", lini.Get("Launcher", "AutoStartMacro") == "1" && lini.Get("Launcher", "Watchdog") == "0" && lini.Get("Launcher", "GameWatchdog") == "0" && store.PendingCount == 0);
            tv.Watchdog = true; tv.GameWatchdog = true; tv.AutoStartMacro = false;
            var qs = new QuickSettingsViewModel(ctx, n => { });
            tv.StopAfter = "6";
            Check("Tools: 'Stop the macro' is the same setting as on Home", qs.StopAfter == "6" && lini.Get("Launcher", "StopAfterHours") == "6");
            tv.StopAfter = "0";
            tv.PictureCheckCommand.Execute(null); tv.CalibrateCommand.Execute(null);
            Check("Tools: picture check and calibration need Roblox open (nothing started)", tools.Count == 0 && toasts.Count(t => t.Contains("Open Roblox first")) == 2);
            ctx.RobloxOpen = () => true; state = new MacroState { State = "Running", Open = true, Locked = true };
            tv.CalibrateCommand.Execute(null);
            Check("Tools: calibration refused while the macro runs", tools.Count == 0 && toasts.Last().Contains("Stop the macro first"));
            Check("Tools: Restart engine refused while the macro runs", !tv.RestartCommand.CanExecute(null));
            state = new MacroState { State = "Stopped", Open = true }; ctx.RobloxOpen = () => false;
            Check("Tools: Restart engine allowed when stopped", tv.RestartCommand.CanExecute(null));
            Check("Tools: the real Startup shortcut was not touched", StartupShortcut.Exists == startupBefore);
            // path tester (fake engine: nothing moves)
            Check("Path tester: lists the route files", tv.Routes.Count >= 90 && tv.Routes.Any(r => r.Value == "wf-pinetree" && r.Label.Contains("walk home from pinetree")), tv.Routes.Count.ToString());
            Check("Path tester: walks home start where you stand, go-to routes from the hive", tv.Route == "wf-pinetree" && !tv.FromHive && ((tv.Route = "gtf-pinetree") != null) && tv.FromHive);
            tv.StatePath = Path.Combine(tmp, "pathtest.ini");
            ctx.RobloxOpen = () => true; int askedPT = 0; tv.Confirm = t => { askedPT++; return false; };
            var sentBefore = new List<EngineCommand>(); ctx.Send = c => { sentBefore.Add(c); return true; };
            tv.TestPathCommand.Execute(null);
            Check("Path tester: asks first; Cancel sends nothing", askedPT == 1 && sentBefore.Count == 0);
            tv.Confirm = t => true; tv.TestPathCommand.Execute(null);
            var pini = new IniFile(tv.StatePath);
            Check("Path tester: OK writes the route and sends command 11", sentBefore.SequenceEqual(new[] { EngineCommand.TestPath }) && pini.Get("PathTest", "Route") == "gtf-pinetree" && pini.Get("PathTest", "FromHive") == "1");
            Check("Path tester: results read", ToolsViewModel.ResultText("wf-pinetree", "done|41.3|1|2026-12-19 12:00:00") == "wf-pinetree took 41.3 s, and ended at your hive."
                && ToolsViewModel.ResultText("x", "done|40|0|t").Contains("NOT") && ToolsViewModel.ResultText("x", "fail:Roblox is not open|t") == "Not tested: Roblox is not open." && ToolsViewModel.ResultText("x", "running|t") == null);
            state = new MacroState { State = "Running", Open = true, Locked = true }; sentBefore.Clear();
            var tv2 = new ToolsViewModel(ctx, remote, () => { }, (a1, a2, a3) => null) { Confirm = t => true, StatePath = tv.StatePath };
            tv2.TestPathCommand.Execute(null);
            Check("Path tester: refused while the macro runs", sentBefore.Count == 0 && toasts.Last().Contains("Stop the macro first"));
            state = new MacroState { State = "Stopped", Open = true }; ctx.RobloxOpen = () => false; ctx.Send = c => true;
            var tview = new ToolsView { DataContext = tv }; var tw = Host(tview);
            Save(tview, Path.Combine(outDir, "tools.png")); tw.Close();

            // ---- the Startup shortcut, as a file in the temporary folder only
            var link = Path.Combine(tmp, "Waggle Hub test.lnk");
            StartupShortcut.Set(true, link);
            Check("Startup shortcut: made, pointing at this copy of Waggle Hub", File.Exists(link) && !StartupShortcut.Sync(link));
            StartupShortcut.Set(false, link);
            Check("Startup shortcut: removed again", !File.Exists(link));

            // ---- phone page server (no network for most checks)
            var cmds = new List<int>();
            var srv = new RemoteServer(store, () => state, n => cmds.Add(n));
            var cfg = srv.Settings();
            Check("Phone page: a 6-digit PIN is made and kept", cfg.Pin.Length == 6 && cfg.Pin.All(char.IsDigit) && srv.Settings().Pin == cfg.Pin && lini.Get("Launcher", "RemotePin") == cfg.Pin);
            string R(string first, string pin = null) => first + "\r\nHost: x\r\n" + (pin != null ? "X-Pin: " + pin + "\r\n" : "") + "\r\n";
            var t0 = new DateTime(2026, 12, 18, 12, 0, 0);
            var page = srv.Respond(R("GET / HTTP/1.1"), t0);
            Check("Phone page: the page itself needs no PIN", page.Status == "200 OK" && Encoding.UTF8.GetString(page.Body).Contains("<title>Waggle Hub</title>"));
            Check("Phone page: status needs the PIN", srv.Respond(R("GET /api/status HTTP/1.1"), t0).Status.StartsWith("401"));
            var stj = Encoding.UTF8.GetString(srv.Respond(R("GET /api/status HTTP/1.1", cfg.Pin), t0).Body);
            Check("Phone page: status with the PIN", stj.StartsWith("{\"state\":\"Stopped\"") && stj.Contains("\"honeyHour\":"), stj);
            Check("Phone page: commands only by POST", srv.Respond(R("GET /api/cmd?c=start HTTP/1.1", cfg.Pin), t0).Status.StartsWith("405") && cmds.Count == 0);
            Check("Phone page: unknown command refused", srv.Respond(R("POST /api/cmd?c=format HTTP/1.1", cfg.Pin), t0).Status.StartsWith("400") && cmds.Count == 0);
            srv.Respond(R("POST /api/cmd?c=stop HTTP/1.1", cfg.Pin), t0);
            Check("Phone page: Stop goes to the hub's Stop", cmds.SequenceEqual(new[] { 3 }));
            for (int i = 0; i < 10; i++) srv.Respond(R("GET /api/status HTTP/1.1", "000000" == cfg.Pin ? "111111" : "000000"), t0.AddSeconds(i));
            Check("Phone page: locked after 10 wrong PINs, even with the right one", srv.Respond(R("GET /api/status HTTP/1.1", cfg.Pin), t0.AddMinutes(1)).Status.StartsWith("429"));
            Check("Phone page: open again 10 minutes later", srv.Respond(R("GET /api/status HTTP/1.1", cfg.Pin), t0.AddMinutes(11)).Status == "200 OK");
            Check("Phone page: other paths are not found", srv.Respond(R("GET /secret HTTP/1.1"), t0).Status.StartsWith("404") && srv.Respond("nonsense", t0).Status.StartsWith("400"));
            // one real request, on this PC only, on a free port
            var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start(); int port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            bool listening = srv.Start(localOnly: true, port: port);
            string body = null;
            var get = Task.Run(() => { try { using (var wc = new WebClient()) body = wc.DownloadString($"http://127.0.0.1:{port}/"); } catch (Exception ex) { body = "error: " + ex.Message; } });
            Pump(get);
            srv.Stop();
            Check("Phone page: answers a real browser request on this PC", listening && body != null && body.Contains("<title>Waggle Hub</title>"), body == null ? "no answer" : body.Length + " characters");

            // ---- engine watchdog (fake clock and actions)
            var now = new DateTime(2026, 12, 18, 12, 0, 0);
            int engineRestarts = 0; string last = "Gathering: Pine Tree";
            bool wdOn = true;
            var wd = new EngineWatchdog { Enabled = () => wdOn, LastLogLine = () => last, Restart = () => engineRestarts++, Toast = note };
            var running = new MacroState { State = "Running", Open = true }; var gone = new MacroState { State = "Not open", Open = false };
            void Crash(int gap = 13) { wd.Tick(running, now); now = now.AddSeconds(1); wd.Tick(gone, now); now = now.AddSeconds(gap); wd.Tick(gone, now); now = now.AddMinutes(1); }
            Crash(5);
            Check("Watchdog: waits 12 s (the engine reloads itself on Stop)", engineRestarts == 0);
            Crash();
            Check("Watchdog: restarts an engine that closed mid-run", engineRestarts == 1);
            last = "End: Macro"; Crash();
            Check("Watchdog: never undoes a normal Stop (End: Macro)", engineRestarts == 1);
            last = "Gathering";
            wd.Tick(running, now); wd.UserStopped = true;   // Stop pressed in the hub during a run
            now = now.AddSeconds(1); wd.Tick(gone, now); now = now.AddSeconds(13); wd.Tick(gone, now); now = now.AddMinutes(1);
            Check("Watchdog: never after Stop in the hub", engineRestarts == 1);
            wdOn = false; Crash();
            Check("Watchdog: off on Tools means off", engineRestarts == 1);
            wdOn = true; Crash(); Crash(); Crash();
            Check("Watchdog: at most 3 restarts an hour", engineRestarts == 3 && toasts.Last().Contains("3 times in an hour"), engineRestarts.ToString());

            // ---- game watchdog
            int robloxClosed = 0; var gnow = now; var frozen = new byte[32 * 18]; bool hung = false;
            var gw = new GameWatchdog { Enabled = () => true, Look = () => (hung, hung ? null : (byte[])frozen.Clone()), CloseRoblox = () => robloxClosed++, Toast = note };
            void Minutes(double m) { for (int i = 0; i < m * 2; i++) { gnow = gnow.AddSeconds(30); gw.Tick(running, 30, gnow); } }
            Minutes(4);
            Check("Game watchdog: a still picture for 4 minutes is fine", robloxClosed == 0);
            Minutes(2);
            Check("Game watchdog: closes Roblox after 5 minutes of the same picture", robloxClosed == 1);
            var moving = new byte[32 * 18];
            gw.Look = () => { moving[0] = (byte)(moving[0] + 50); return (false, (byte[])moving.Clone()); };
            Minutes(10);
            Check("Game watchdog: a moving picture never counts", robloxClosed == 1);
            gw.Look = () => (true, null);
            Minutes(6);
            Check("Game watchdog: a hung window counts too", robloxClosed == 2);
            Minutes(6);
            Check("Game watchdog: at most 2 times an hour", robloxClosed == 2 && toasts.Last().Contains("left it alone"));
            gw.Tick(new MacroState { State = "Paused", Open = true }, 30, gnow);

            // ---- the window: Waggle AI, remembered page, closing
            var vm = new MainViewModel(store);
            store.IsLocked = isLocked; store.EngineOpen = () => false; store.RestartEngine = () => { };
            string asked = null;
            vm.AskComingSoon = n => { asked = n; return false; };
            var before = vm.CurrentPage;
            vm.NavigateTo("Waggle AI");
            Check("Waggle AI: says coming soon and stays on the page you were on", asked == "Waggle AI" && vm.CurrentPage == before && vm.Nav.Single(n => n.IsSelected).Name == "Home");
            {   // a sidebar entry checked without a click (keyboard, accessibility tools) opens its page
                var nw = new MainWindow { DataContext = vm, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false };
                nw.Show(); nw.UpdateLayout();
                var rbs = new List<System.Windows.Controls.RadioButton>();
                void Walk(DependencyObject d) { for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) { var ch = System.Windows.Media.VisualTreeHelper.GetChild(d, i); if (ch is System.Windows.Controls.RadioButton r) rbs.Add(r); Walk(ch); } }
                Walk(nw.NavList);
                var mv = rbs.First(r => ((NavItem)r.DataContext).Name == "Movement");
                mv.IsChecked = true; nw.UpdateLayout();
                Check("Sidebar: an entry checked without a click opens its page", vm.CurrentPage is MovementViewModel, vm.CurrentPage?.GetType().Name);
                var ai = rbs.First(r => ((NavItem)r.DataContext).Name == "Waggle AI");
                ai.IsChecked = true; nw.UpdateLayout(); nw.SyncNav();
                Check("Sidebar: a locked entry checked stays on the open page, which stays lit", vm.CurrentPage is MovementViewModel && mv.IsChecked == true && ai.IsChecked != true);
                nw.Close();
            }
            vm.RememberPage = true; vm.NavigateTo("Boost");
            Check("Remembered page: written when a page is opened", lini.Get("Launcher", "Page") == "Boost");
            var vm2 = new MainViewModel(store); store.IsLocked = isLocked; store.EngineOpen = () => false; store.RestartEngine = () => { };
            vm2.OpenStartPage();
            Check("Remembered page: opened next time", vm2.CurrentPage is BoostViewModel);
            store.WriteNow("Launcher", "Page", "Planters", "Launcher", out _);
            var vm3 = new MainViewModel(store); store.IsLocked = isLocked; store.EngineOpen = () => false; store.RestartEngine = () => { };
            vm3.OpenStartPage();
            Check("Remembered page: the old Planters page opens the Planters tab of Tasks", vm3.CurrentPage is TasksViewModel t3 && t3.Tab == "Planters");
            vm.RememberPage = false;
            // closing, with fakes for the engine
            var acts = new List<string>();
            vm.EngineAlive = () => true; vm.EngineStopAll = () => acts.Add("stopall"); vm.EngineSend = c => { acts.Add("send " + c); return true; }; vm.StopWaitMs = 0;
            vm.SetStateForTest(new MacroState { State = "Stopped", Open = true });
            Check("Closing: the engine closes with the hub when the macro is not running", vm.Close(() => { acts.Add("asked"); return null; }) && acts.SequenceEqual(new[] { "stopall" }));
            acts.Clear(); vm.SetStateForTest(new MacroState { State = "Running", Open = true, Locked = true });
            Check("Closing while running: Cancel keeps the hub open", !vm.Close(() => null) && acts.Count == 0);
            Check("Closing while running: No keeps the macro running", vm.Close(() => false) && acts.Count == 0);
            Check("Closing while running: Yes stops it, then closes the engine", vm.Close(() => true) && acts.SequenceEqual(new[] { "send Stop", "stopall" }));
            acts.Clear(); vm.EngineAlive = () => false;
            Check("Closing: nothing to close when the engine is off", vm.Close(() => true) && acts.Count == 0);
            store.WriteNow("Launcher", "Page", "", "Launcher", out _);

            // ---- first-time setup (a made-up Roblox settings file)
            var rx = Path.Combine(tmp, "GlobalBasicSettings_13.xml");
            File.WriteAllText(rx, "<roblox><Item><Properties><bool name=\"CameraYInverted\">true</bool><token name=\"ComputerMovementMode\">2</token><token name=\"GraphicsQualityLevel\">21</token></Properties></Item></roblox>");
            store.WriteNow("Launcher", "SetupDone", "0", "Launcher", out _);
            var su = new SetupViewModel(ctx, () => rx);
            Check("Setup: shown until Done, and reads Roblox's settings", su.Show && su.RobloxKind == "warn" && su.RobloxProblems.Select(x => x.Fix).SequenceEqual(new[] { "Turn off Inverted Camera", "Set Movement Mode to Keyboard" }),
                string.Join("; ", su.RobloxProblems.Select(x => x.Fix)));
            File.WriteAllText(rx, "<roblox><bool name=\"CameraYInverted\">false</bool><token name=\"GraphicsQualityLevel\">21</token></roblox>");
            su.CheckRobloxCommand.Execute(null);
            Check("Setup: good Roblox settings say so", su.RobloxKind == "ok" && su.RobloxProblems.Count == 0);
            var su2 = new SetupViewModel(ctx, () => null);
            Check("Setup: no Roblox settings file is a warning, not a crash", su2.RobloxKind == "warn" && su2.RobloxText.Contains("not found"));
            Check("Setup: the keys sentence names the hotkeys", su.KeysText.Contains("W A S D") && su.KeysText.Contains(store.Get("Settings", "StartHotkey") is string hk && hk != "" ? hk : "F1"));
            su.DoneCommand.Execute(null);
            Check("Setup: Done hides it (launcher.ini, saved at once)", !su.Show && lini.Get("Launcher", "SetupDone") == "1" && store.PendingCount == 0);
            var sv = new SettingsViewModel(store, note, () => false); bool shown = false; sv.ShowSetup = () => shown = true;
            sv.ShowSetupCommand.Execute(null);
            Check("Setup: Settings shows it again", su.Show && shown);

            // ---- carrying an older install over (a made-up engine folder)
            var eng = Path.Combine(tmp, "old-engine");
            foreach (var d in new[] { "settings", "paths", "patterns", @"navigation\paths", @"navigation\patterns" }) Directory.CreateDirectory(Path.Combine(eng, d));
            File.WriteAllText(Path.Combine(eng, @"settings\nm_config.ini"), "[Settings]\r\nHiveSlot=5\r\n");
            File.WriteAllText(Path.Combine(eng, @"patterns\MyOwnPattern.ahk"), "Walk(1)");
            File.WriteAllText(Path.Combine(eng, @"paths\gtf-rose.ahk"), "old");
            File.WriteAllText(Path.Combine(eng, @"navigation\paths\gtf-rose.ahk"), "new");
            var moved = Migration.Run(eng);
            Check("Carry-over: nm_config.ini becomes wh_config.ini with HiveSlot=5", File.ReadAllText(Path.Combine(eng, @"settings\wh_config.ini")).Contains("HiveSlot=5") && !File.Exists(Path.Combine(eng, @"settings\nm_config.ini")));
            Check("Carry-over: a player's own pattern moves to navigation\\patterns", File.Exists(Path.Combine(eng, @"navigation\patterns\MyOwnPattern.ahk")) && !Directory.Exists(Path.Combine(eng, "patterns")));
            Check("Carry-over: a newer route is not overwritten by an old one", File.ReadAllText(Path.Combine(eng, @"navigation\paths\gtf-rose.ahk")) == "new" && File.Exists(Path.Combine(eng, @"paths\gtf-rose.ahk")));
            Check("Carry-over: nothing to do the second time", Migration.Run(eng).Count == 0 && moved.Count == 2, string.Join("; ", moved));
        }
    }
}
