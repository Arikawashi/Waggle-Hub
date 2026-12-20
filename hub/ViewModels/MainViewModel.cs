// The window: navigation, status bar, Start / Pause / Stop. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class MainViewModel : ObservableObject {
        readonly SettingsStore _config;
        readonly EngineService _engine = new EngineService();
        readonly EngineLog _log = new EngineLog();
        readonly DispatcherTimer _timer;
        readonly Dictionary<string, object> _pages = new Dictionary<string, object>();
        DateTime? _pendingStart;
        int _tick;
        MacroState _state = new MacroState();

        public MainViewModel(SettingsStore settings) {
            _config = settings;
            _config.IsLocked = () => _state.Locked;
            _config.EngineOpen = () => _engine.IsRunning;
            _config.RestartEngine = _engine.Restart;
            _config.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(SettingsStore.PendingCount)) OnPropertyChanged(nameof(PendingText)); };
            SaveCommand = new RelayCommand(() => { var ok = _config.Save(out var msg); Toast(msg, ok ? "ok" : "warn"); }, () => !_state.Locked);
            DiscardCommand = new RelayCommand(() => { _config.Discard(); Toast("Changes discarded.", "info"); });
            Home = new HomeViewModel(_config);
            Nav = new ObservableCollection<NavItem> {
                new NavItem { Name = "Home", Glyph = "\uE80F", GroupHeader = "OVERVIEW" },
#if !PUBLIC
                new NavItem { Name = "Waggle AI", Glyph = "\uE99A", Locked = true },   // unreleased: Developer Edition only
#endif
                new NavItem { Name = "Gather", Glyph = "\uE707", GroupHeader = "AUTOMATION" },
                new NavItem { Name = "Tasks", Glyph = "\uE9D5" },
                new NavItem { Name = "Boost", Glyph = "\uE945" },
                new NavItem { Name = "Quests", Glyph = "\uE8BD" },
                new NavItem { Name = "Movement", Glyph = "\uE805" },
                new NavItem { Name = "Tools", Glyph = "\uE90F", GroupHeader = "SYSTEM" },
                new NavItem { Name = "Discord", Glyph = "\uE8F2" },
                new NavItem { Name = "Settings", Glyph = "\uE713" },
                new NavItem { Name = "About", Glyph = "\uE946" },
            };
            _pages["Home"] = Home;
            Home.Quick = new QuickSettingsViewModel(Ctx, NavigateTo);
            Home.Setup = new SetupViewModel(Ctx);
            Home.Quick.AutoStopChanged += () => _autoStopDone = false;
            Home.Honey = new HoneyChartViewModel(() => _state.State);
            Home.Honey.Update();
            MakeWatchdogs();
            EngineAlive = () => _engine.AnyProcess; EngineStopAll = _engine.StopAll; EngineSend = c => _engine.Send(c);
            NavigateCommand = new RelayCommand(p => Navigate((NavItem)p));
            StartCommand = new RelayCommand(Start, () => _state.State != "Paused");
            PauseCommand = new RelayCommand(() => Send(EngineCommand.Pause), () => _state.State == "Running" || _state.State == "Paused");
            StopCommand = new RelayCommand(() => Send(EngineCommand.Stop));
            RestartEngineCommand = new RelayCommand(() => { _engine.Restart(); Toast("Restarting the engine...", "info"); }, () => !_state.Locked);
            Navigate(Nav[0]);

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => Tick();
        }

        public System.Windows.Input.ICommand RestartEngineCommand { get; private set; }

        public void StartTimer() { Tick(); _timer.Start(); }

        // ---------------------------------------------------------------- navigation
        public ObservableCollection<NavItem> Nav { get; private set; }
        public HomeViewModel Home { get; private set; }
        object _page; NavItem _current;
        public object CurrentPage { get { return _page; } private set { Set(ref _page, value); } }
        public ICommand NavigateCommand { get; private set; }

        // ---------------------------------------------------------------- unsaved changes and lock
        public SettingsStore Settings => _config;
        public ICommand SaveCommand { get; }
        public ICommand DiscardCommand { get; }
        public string PendingText => _config.PendingCount == 1 ? "1 unsaved change" : _config.PendingCount + " unsaved changes";
        bool _locked;
        /// <summary>True while the macro runs: settings pages are read-only then.</summary>
        public bool Locked { get => _locked; private set { if (Set(ref _locked, value)) OnPropertyChanged(nameof(PageLocked)); } }
        /// <summary>The page shown holds settings and the macro is running (Home, Waggle AI and About are never locked).</summary>
        public bool PageLocked => _locked && _current != null && _current.Name != "Home" && _current.Name != "About" && _current.Name != "Tools" && !_current.Locked;

        /// <summary>For tests: show a page by name.</summary>
        public void NavigateTo(string name) { foreach (var n in Nav) if (n.Name == name) { Navigate(n); return; } }

        /// <summary>A page's view model, made on first use (without showing the page).</summary>
        public object PageFor(string name) {
            var item = Nav.First(n => n.Name == name);
            if (!_pages.TryGetValue(name, out var vm)) { vm = MakePage(item); _pages[name] = vm; }
            return vm;
        }
        public PageContext Context => Ctx;

        /// <summary>
        /// After the window is shown (never in test runs): keep the Startup shortcut pointing here, calibrate pictures once
        /// on the very first start with the game open (read-only), open the engine so F1/F2/F3 work, press Start when opened
        /// with Windows and "Also press Start" is on, and turn the phone page on if it was on.
        /// </summary>
        public async System.Threading.Tasks.Task StartUp(bool autoStart, bool phonePage = true) {
            StartupShortcut.Sync();
            if (_config.Get("Launcher", "CalibratedOnce", "Launcher") != "1" && !_engine.IsRunning && RobloxWindow.Find() != null) {
                try {
                    var ok = await System.Threading.Tasks.Task.Run(() => {
                        using (var cal = Process.Start(new ProcessStartInfo(Paths.EngineExe, "\"" + System.IO.Path.Combine(Paths.Engine, @"tools\Calibrate.ahk") + "\"") { WorkingDirectory = Paths.Engine, UseShellExecute = false, CreateNoWindow = true })) {
                            if (cal.WaitForExit(30000)) return cal.ExitCode == 0;
                            cal.Kill(); return false;
                        }
                    });
                    if (ok) { _config.WriteNow("Launcher", "CalibratedOnce", "1", "Launcher", out _); App.Log("First-start calibration done"); }
                    else App.Log("First-start calibration: game screen not readable, will try again next start");
                } catch (Exception ex) { App.Log("First-start calibration failed: " + ex.Message); }
            }
            if (!_engine.IsRunning) { _engine.Launch(); App.Log("Started the engine (hidden)"); }
            if (autoStart && _config.Get("Launcher", "AutoStartMacro", "Launcher") == "1") { _pendingStart = DateTime.Now; App.Log("Started with Windows: pressing Start once the engine has loaded"); }
            if (phonePage && Remote.Settings().On) Remote.Start();
        }

        // what closing does to the engine (the self-test replaces these with fakes)
        public Func<bool> EngineAlive;
        public Action EngineStopAll;
        public Func<EngineCommand, bool> EngineSend;
        public int StopWaitMs = 1500;
        /// <summary>For tests: the macro state the next decisions use.</summary>
        public void SetStateForTest(MacroState st) => _state = st;

        /// <summary>The page to open with: the last one shown ("Planters" was a page before it became a tab of Tasks).</summary>
        public void OpenStartPage() {
            var start = _config.Get("Launcher", "Page", "Launcher");
            if (start == "Planters") { NavigateTo("Tasks"); if (CurrentPage is TasksViewModel t) t.Tab = "Planters"; return; }
            var item = Nav.FirstOrDefault(n => n.Name == start && !n.Locked);
            if (item != null) Navigate(item);
        }

        /// <summary>
        /// Closing: the hidden engine belongs to the hub, so it closes too, unless the macro is running and the user wants
        /// it to keep going. Returns false to cancel. ask: Yes = stop and close, No = keep running, null = cancel.
        /// </summary>
        public bool Close(Func<bool?> askKeepRunning) {
            Watchdog.Closing = true;
            _remote?.Stop();
            if (EngineAlive()) {
                if (_state.State == "Running" || _state.State == "Paused") {
                    var r = askKeepRunning();
                    if (r == null) { Watchdog.Closing = false; return false; }
                    if (r == true) { EngineSend(EngineCommand.Stop); System.Threading.Thread.Sleep(StopWaitMs); EngineStopAll(); }
                } else EngineStopAll();
            }
            _timer.Stop();
            App.Log("Launcher closed");
            return true;
        }

        void Navigate(NavItem item) {
            if (item == null || item == _current) return;
            if (item.Locked) { ComingSoon(item.Name); return; }
            if (_current != null) _current.IsSelected = false;
            _current = item; item.IsSelected = true;
            object vm;
            if (!_pages.TryGetValue(item.Name, out vm)) { vm = MakePage(item); _pages[item.Name] = vm; }
            CurrentPage = vm;
            OnPropertyChanged(nameof(PageLocked));
            if (RememberPage) _config.WriteNow("Launcher", "Page", item.Name, "Launcher", out _);   // opens on this page next time
        }

        /// <summary>Set once the start page is open (never in test or benchmark runs).</summary>
        public bool RememberPage { get; set; }

        /// <summary>A locked page (Waggle AI): says it is coming soon and offers the Discord server.</summary>
        public Func<string, bool> AskComingSoon = name => System.Windows.MessageBox.Show(
            $"{name} is coming soon!\n\nIt is still being built and tested. Updates are posted on the Waggle Hub Discord server and on GitHub.\n\nOpen the Discord server now?",
            $"{name} - coming soon", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information) == System.Windows.MessageBoxResult.Yes;
        void ComingSoon(string name) {
            if (AskComingSoon(name)) Process.Start(new ProcessStartInfo(AppInfo.DiscordInvite) { UseShellExecute = true })?.Dispose();
            // the sidebar keeps showing the page that was open
            foreach (var n in Nav) n.IsSelected = n == _current;
        }

        /// <summary>A page view model for a page name.</summary>
        public void RegisterPage(string name, object vm) => _pages[name] = vm;

        /// <summary>Pages that have moved to C#; the rest are placeholders until their step of the migration.</summary>
        PageContext _ctx;
        PageContext Ctx => _ctx ?? (_ctx = new PageContext { Store = _config, Toast = Toast, State = () => _state, Send = c => _engine.Send(c) });

        object MakePage(NavItem item) {
            switch (item.Name) {
                case "Tools": {
                    var t = new ToolsViewModel(Ctx, Remote, () => _engine.Restart());
                    t.AutoStopChanged += () => _autoStopDone = false;
                    return t;
                }
                case "Gather": return new GatherViewModel(Ctx);
                case "Tasks": return new TasksViewModel(Ctx);
                case "Quests": return new QuestsViewModel(Ctx);
                case "Boost": return new BoostViewModel(Ctx);
                case "Movement": return new MovementViewModel(Ctx);
                case "About": return new AboutViewModel(Toast);
                case "Discord": return new DiscordViewModel(_config, Toast, () => _state.Locked);
                case "Settings": return new SettingsViewModel(_config, Toast, () => _state.Locked) { ShowSetup = () => NavigateTo("Home") };
                default: return new PlaceholderViewModel(item.Name, item.Glyph, item.Locked);
            }
        }

        // ---------------------------------------------------------------- engine commands
        public ICommand StartCommand { get; private set; }
        public ICommand PauseCommand { get; private set; }
        public ICommand StopCommand { get; private set; }

        // Pre-flight first, then open the engine or send Start.
        async void Start() {
            Watchdog.UserStopped = false;
            if (_state.State == "Running") { Toast("The macro is already running.", "info"); return; }
            if (_state.State != "Paused") {
                bool ok;
                var bad = (await System.Threading.Tasks.Task.Run(() => Preflight.Run(_config, out ok)))
                    .Where(c => c.State == "fail" && c.Name != "Nothing covering the game").ToList();
                if (bad.Count > 0) { Toast("Not started: " + bad[0].Detail + " " + bad[0].Fix, "warn"); Navigate(Nav[0]); return; }
            }
            if (!_engine.IsRunning) {
                if (_engine.Launch()) { _pendingStart = DateTime.Now; Toast("Starting the engine. The macro starts as soon as it has loaded...", "info"); }
                else Toast("The engine could not be found in " + Paths.Engine + ".", "warn");
                return;
            }
            if (_engine.Send(EngineCommand.Start)) Toast("Starting the macro.", "ok"); else _pendingStart = DateTime.Now;
        }

        void Send(EngineCommand cmd) {
            if (cmd == EngineCommand.Stop) { _pendingStart = null; Watchdog.UserStopped = true; }
            if (!_engine.IsRunning) { Toast("The engine is not running.", "info"); return; }
            if (_engine.Send(cmd)) Toast(cmd == EngineCommand.Pause ? "Pause / resume sent." : "Stopping the macro.", "ok");
            else Toast("The engine did not answer. It may still be loading.", "warn");
        }

        // ---------------------------------------------------------------- toast
        string _toast = "", _toastKind = "info"; bool _toastOn; DateTime _toastUntil;
        public string ToastText { get { return _toast; } private set { Set(ref _toast, value); } }
        public string ToastKind { get { return _toastKind; } private set { Set(ref _toastKind, value); } }
        public bool ToastVisible { get { return _toastOn; } private set { Set(ref _toastOn, value); } }
        void Toast(string text, string kind) { ToastText = text; ToastKind = kind; ToastVisible = true; _toastUntil = DateTime.Now.AddSeconds(5); }

        // ---------------------------------------------------------------- status bar
        string _sbText = "Engine off", _sbKind = "off", _sbRuntime = "—", _sbHoney = "—", _sbLeft = "", _rbText = "Roblox closed", _rbKind = "off";
        string _startLabel = "Start", _pauseLabel = "Pause", _version = "v" + AppInfo.Version;
        public string StatusText { get { return _sbText; } private set { Set(ref _sbText, value); } }
        public string StatusKind { get { return _sbKind; } private set { Set(ref _sbKind, value); } }
        public string StatusRuntime { get { return _sbRuntime; } private set { Set(ref _sbRuntime, value); } }
        public string StatusHoney { get { return _sbHoney; } private set { Set(ref _sbHoney, value); } }
        public string StatusLeft { get { return _sbLeft; } private set { Set(ref _sbLeft, value); } }
        public string RobloxText { get { return _rbText; } private set { Set(ref _rbText, value); } }
        public string RobloxKind { get { return _rbKind; } private set { Set(ref _rbKind, value); } }
        public string StartLabel { get { return _startLabel; } private set { Set(ref _startLabel, value); } }
        public string PauseLabel { get { return _pauseLabel; } private set { Set(ref _pauseLabel, value); } }
        public string Version { get { return _version; } }
        public string StartKey { get { return _config.Get("Settings", "StartHotkey"); } }
        public string PauseKey { get { return _config.Get("Settings", "PauseHotkey"); } }
        public string StopKey { get { return _config.Get("Settings", "StopHotkey"); } }

        bool _autoStopDone;
        DateTime _tickNow;

        // ---------------------------------------------------------------- watchdogs and the phone page
        public EngineWatchdog Watchdog { get; private set; }
        public GameWatchdog GameWatchdog { get; private set; }
        RemoteServer _remote;
        public RemoteServer Remote => _remote ?? (_remote = new RemoteServer(_config, () => _state, n => { if (n == 1) Start(); else Send((EngineCommand)n); }));

        void MakeWatchdogs() {
            Watchdog = new EngineWatchdog {
                Enabled = () => _config.Get("Launcher", "Watchdog", "Launcher") != "0",
                LastLogLine = () => { var e = _log.Entries(); return e.Count > 0 ? e[e.Count - 1].Text : ""; },
                Restart = () => { _engine.Launch(); _pendingStart = DateTime.Now; },
                Toast = Toast };
            GameWatchdog = new GameWatchdog {
                Enabled = () => _config.Get("Launcher", "GameWatchdog", "Launcher") != "0",
                Look = () => {
                    var rb = RobloxWindow.Find();
                    if (rb == null || Native.IsIconic(rb.Hwnd)) return null;
                    if (Native.IsHungAppWindow(rb.Hwnd)) return (true, null);   // checked first: a picture of a hung window would wait on it
                    using (var bmp = Native.CaptureWindow(rb.Hwnd)) return (false, bmp == null ? null : Native.Thumb(bmp));
                },
                CloseRoblox = () => {
                    var rb = RobloxWindow.Find(); if (rb == null) return;
                    try { using (var p = Process.GetProcessById(rb.Pid)) p.Kill(); } catch (Exception ex) { App.Log("Game watchdog: could not close Roblox: " + ex.Message); }
                },
                Toast = Toast };
        }
        /// <summary>Stops the macro after the set number of hours of running (launcher.ini StopAfterHours, 0 = never). Port of Invoke-AutoStop.</summary>
        void AutoStop(MacroState st) {
            if (st.State != "Running" && st.State != "Paused") { _autoStopDone = false; return; }
            double.TryParse(_config.Get("Launcher", "StopAfterHours", "Launcher"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hrs);
            if (hrs <= 0 || !st.BeganAt.HasValue || _autoStopDone || App.TestMode) return;
            if ((DateTime.Now - st.BeganAt.Value).TotalHours >= hrs) {
                _autoStopDone = true;
                App.Log($"Auto-stop after {hrs} h");
                _engine.Send(EngineCommand.Stop);
                Toast($"Stopped the macro: it ran for the {hrs} hour(s) set on the Tools page.", "info");
            }
        }
        public void ResetAutoStop() => _autoStopDone = false;

        void Tick() {
            _state = _log.State(_engine.IsRunning);
            var st = _state;
            _tickNow = DateTime.Now;
            // opening the engine from Start: press Start once its window answers (every 2 s, up to 60 s)
            if (_pendingStart.HasValue) {
                if (st.State == "Running" || st.State == "Paused") _pendingStart = null;
                else if ((_tickNow - _pendingStart.Value).TotalSeconds > 60) { _pendingStart = null; Toast("The engine started but the macro did not. Press Start again.", "warn"); }
                else if (_tick % 2 == 0) _engine.Send(EngineCommand.Start);
            }
            if (!App.TestMode) { Watchdog.Tick(st, _tickNow); GameWatchdog.Tick(st, _tick + 1, _tickNow); }
            Locked = st.Locked;
            if (++_tick % 2 == 0) _config.SyncFromDisk();
            if (_tick % 30 == 0 && CurrentPage is IRefreshPage rp) rp.Refresh();
            if (_tick % 15 == 0 && CurrentPage == Home) Home.Honey.Update();
            OnPropertyChanged(nameof(StartKey)); OnPropertyChanged(nameof(PauseKey)); OnPropertyChanged(nameof(StopKey));
            double runtime = _config.GetNumber("Status", "SessionRuntime", 0);
            if ((st.State == "Running" || st.State == "Paused") && st.BeganAt.HasValue) runtime += (DateTime.Now - st.BeganAt.Value).TotalSeconds;

            if (CurrentPage == Home) Home.Refresh(st, _log, runtime);
            Home.SetAutoStop(_config.Get("Launcher", "StopAfterHours", "Launcher"));
            AutoStop(st);

            // stopped: "Ready" / "Not ready" only from a check of the last minute, otherwise "Idle"
            bool fresh = Home.ChecksFresh, blocked = fresh && Home.Blocking.Count > 0;
            StatusKind = st.State == "Running" ? "running" : st.State == "Paused" ? "paused" : st.State == "Stopped" ? (blocked ? "notready" : "ready") : st.State == "Error" ? "error" : "off";
            string label = st.State == "Not open" ? "Engine off" : st.State == "Stopped" ? (blocked ? "Not ready" : fresh ? "Ready" : "Idle") : st.State;
            StatusText = (st.State == "Running" || st.State == "Paused") && st.Task != "" ? st.State + " · " + st.Task : st.State == "Error" ? "Stopped · " + st.Error : label;
            TimeSpan? left = st.LimitEnd.HasValue ? st.LimitEnd.Value - DateTime.Now : (TimeSpan?)null;
            StatusLeft = left.HasValue && left.Value.TotalSeconds > 0 ? string.Format("{0}:{1:00} left in field", (int)Math.Floor(left.Value.TotalMinutes), left.Value.Seconds) : "";
            double perH = _config.GetNumber("Status", "WaggleHoneyPerHour", 0);
            // only live numbers in the status bar: the engine keeps the last session's after a stop (Home labels those)
            bool live = st.State == "Running" || st.State == "Paused";
            StatusHoney = live && perH > 0 ? FormatBig(perH) : "—";
            StatusRuntime = live && runtime > 0 ? HomeViewModel.FormatDuration(runtime) : "—";
            var rb = RobloxWindow.Find();
            if (rb == null) { RobloxText = "Roblox closed"; RobloxKind = "off"; }
            else if (Native.IsIconic(rb.Hwnd)) { RobloxText = "Roblox minimised"; RobloxKind = "paused"; }
            else { RobloxText = "Roblox open"; RobloxKind = "running"; }
            StartLabel = st.State == "Running" ? "Running" : st.State == "Paused" ? "Paused" : "Start";
            PauseLabel = st.State == "Paused" ? "Resume" : "Pause";
            if (ToastVisible && DateTime.Now > _toastUntil) ToastVisible = false;
            CommandManager.InvalidateRequerySuggested();
        }

        public static string FormatBig(double n) {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            if (n >= 1e15) return (n / 1e15).ToString("0.##", c) + "Q";
            if (n >= 1e12) return (n / 1e12).ToString("0.##", c) + "T";
            if (n >= 1e9) return (n / 1e9).ToString("0.##", c) + "B";
            if (n >= 1e6) return (n / 1e6).ToString("0.#", c) + "M";
            if (n >= 1e3) return (n / 1e3).ToString("0.#", c) + "K";
            return n.ToString("0", c);
        }
    }
}
