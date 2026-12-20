// Start-up: one copy only, settings, the window, test switches. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using WaggleHub.Services;
using WaggleHub.ViewModels;
using WaggleHub.Views;

namespace WaggleHub {
    public partial class App : Application {
        /// <summary>Started for a picture or a measurement: the hub never sends commands to the engine on its own then (auto-stop).</summary>
        public static bool TestMode;

        // The hub's own single-instance name.
        // one lock, so only one Waggle Hub runs at a time
        const string MutexName = @"Local\WaggleHub.Launcher";
        Mutex _single;

        /// <summary>Time since the process was created (includes .NET start-up, like an outside stopwatch would).</summary>
        public static double SinceProcessStart {
            get { using (var p = Process.GetCurrentProcess()) return (DateTime.Now - p.StartTime).TotalSeconds; }
        }

        protected override void OnStartup(StartupEventArgs e) {
            base.OnStartup(e);
            var args = e.Args;
            bool Has(string a) => Array.IndexOf(args, a) >= 0;
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }

#if !PUBLIC
            // Developer Edition only: the self-test and the picture / timing switches are not compiled into the Public Edition
            if (Arg("--selftest") != null) { TestMode = true; ShutdownMode = ShutdownMode.OnExplicitShutdown; SelfTest.Run(Arg("--selftest")); return; }

            bool test = Arg("--snap") != null || Has("--offscreen") || Has("--fps");
            TestMode = test;
            // --bench: a normal window for measuring start-up, but nothing that touches the engine, the phone page,
            // the Startup shortcut or the remembered page (the benchmark opens and closes the hub many times)
            bool bench = Has("--bench");
            if (bench) TestMode = true;
#else
            const bool test = false, bench = false;
#endif
            if (!test) {
                // one copy: a second start brings the open window forward instead
                _single = new Mutex(false, MutexName);
                bool owned;
                try { owned = _single.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
                if (!owned) { Log("Second start: Waggle Hub is already open, bringing it to the front"); BringOtherToFront(); Shutdown(); return; }
            }

            if (!test && !bench) {
                // anything unexpected: written to the log and shown once, instead of the window just vanishing
                DispatcherUnhandledException += (s, a) => {
                    Log("FATAL: " + a.Exception.GetType().Name + ": " + a.Exception.Message + " | " + (a.Exception.StackTrace ?? "").Replace(Environment.NewLine, " <- "));
                    MessageBox.Show("Waggle Hub hit a problem:\n\n" + a.Exception.Message + "\n\nDetails are in automation\\launcher.log. Closing and opening Waggle Hub again usually helps; if it keeps happening, report it on GitHub with that log.",
                        "Waggle Hub", MessageBoxButton.OK, MessageBoxImage.Error);
                    a.Handled = true;
                };
                Log("Waggle Hub " + AppInfo.Version + " starting (C# hub)");
                // own taskbar identity, the same as the classic hub's, so a pinned Waggle Hub groups this window
                try { SetCurrentProcessExplicitAppUserModelID("WaggleHub.Launcher"); } catch { }
                // an older install: carried over once, before the settings are read
                try { foreach (var m in Migration.Run(Paths.Engine)) Log("Carried over from an older version: " + m); }
                catch (Exception ex) { Log("Carry-over from an older version failed: " + ex.Message); }
            }
            var store = SettingsStore.ForInstall();
            store.LoadDefaults(Paths.EngineScript);
            SettingsStore.Current = store;
            ThemeMotion.Apply(this, Motion.Get(store));   // the theme's own animations follow Full / Reduced / Off
            var vm = new MainViewModel(store);
            if (!test && !bench) { vm.OpenStartPage(); vm.RememberPage = true; }   // built before the window is shown, so the first frame already has it
            var w = new MainWindow { DataContext = vm };
            var launcher = new IniFile(store.PathOf("Launcher"));
            if (test) {
                w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -20000; w.Top = -20000; w.ShowActivated = false; w.ShowInTaskbar = false;
            } else {
                w.RestorePlacement(launcher);
                w.Closing += (s, a) => {
                    if (store.HasPending) {
                        var r = MessageBox.Show(w, $"You have {store.PendingCount} unsaved change(s). Save them before closing?", "Waggle Hub", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                        if (r == MessageBoxResult.Cancel) { a.Cancel = true; return; }
                        if (r == MessageBoxResult.Yes && !store.Save(out var msg)) { MessageBox.Show(w, msg, "Waggle Hub"); a.Cancel = true; return; }
                    }
                    if (!bench && !vm.Close(() => {
                            var r = MessageBox.Show(w, "The macro is still running.\n\nYes: stop it and close Waggle Hub.\nNo: keep it running in the background (F2 pauses, F3 stops).",
                                "Waggle Hub", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                            return r == MessageBoxResult.Cancel ? (bool?)null : r == MessageBoxResult.Yes;
                        })) { a.Cancel = true; return; }
                    if (!bench) w.SavePlacement(launcher);
                };
            }
            w.ContentRendered += (s, a) => {
                Log($"start-up: main window shown at {SinceProcessStart:0.00} s");
                vm.StartTimer();
                if (!test && !bench) { _ = vm.StartUp(Has("-AutoStart") || Has("--autostart"), phonePage: !Has("--no-phone-page")); WatchEngineFocus(w); }
#if !PUBLIC
                Diagnostics.Expand = Has("--expand");
                // --size WxH: the window size for pictures (layout checks at small sizes and high display scaling)
                if (Arg("--size") != null) { var wh = Arg("--size").Split('x'); w.MinWidth = 0; w.MinHeight = 0; w.Width = double.Parse(wh[0]); w.Height = double.Parse(wh[1]); }
                if (Arg("--snap") != null && Arg("--pages") != null) Diagnostics.SnapPages(w, vm, Arg("--snap"), Arg("--pages").Split(','));
                else if (Arg("--snap") != null) Diagnostics.Snap(w, vm, Arg("--snap"));
                if (Has("--fps")) Diagnostics.MeasureFps(w, vm);
                if (Arg("--exit-after") != null) Diagnostics.ExitAfter(w, double.Parse(Arg("--exit-after"), System.Globalization.CultureInfo.InvariantCulture));
#endif
            };
            MainWindow = w;
            w.Show();
        }

        /// <summary>
        /// For 15 s after start-up: if the engine (or one of its helper scripts) takes the focus while loading, give it back
        /// to the hub.
        /// </summary>
        static void WatchEngineFocus(Window w) {
            var end = DateTime.Now.AddSeconds(15); bool logged = false;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            var root = Paths.Engine.TrimEnd('\\') + "\\";
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += (s, e) => {
                if (DateTime.Now > end || !w.IsVisible) { t.Stop(); return; }
                var pid = Native.ForegroundPid();
                if (pid == 0 || pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) return;
                string path = null;
                try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) path = p.MainModule?.FileName; } catch { }
                if (path == null || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;
                var ok = Native.TakeFocusBack(hwnd);
                if (!logged) { logged = true; Log($"Start-up: the engine took the focus, gave it back to the hub ({(ok ? "done" : "refused by Windows")})"); }
            };
            t.Start();
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        static void BringOtherToFront() {
            foreach (var h in Native.WindowsOfClassPrefix("HwndWrapper"))
                if (Native.Title(h) == "Waggle Hub") { if (Native.IsIconic(h)) Native.ShowWindow(h, 9); Native.SetForegroundWindow(h); return; }
        }

        protected override void OnExit(ExitEventArgs e) { _single?.Dispose(); base.OnExit(e); }

        /// <summary>
        /// automation\launcher.log, the launcher's log (the folder is made when missing). Test, picture and
        /// benchmark runs write to test.log next to the program instead, so they never fill the real log.
        /// </summary>
        public static void Log(string line) {
            try {
                string file;
                if (TestMode) file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test.log");
                else { var dir = Path.Combine(Paths.Root, "automation"); Directory.CreateDirectory(dir); file = Path.Combine(dir, "launcher.log"); }   // a fresh install has no automation folder yet
                File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + Environment.NewLine);
            } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }
}
