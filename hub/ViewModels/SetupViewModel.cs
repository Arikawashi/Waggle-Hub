// First-time setup on Home: hive slot, movement speed (read from the game), the keys the macro presses, Roblox's own
// settings and the language, on one card. Shown until "Done" (launcher.ini [Launcher] SetupDone=1); Settings can show it
// again. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class SetupViewModel : ObservableObject {
        readonly PageContext _ctx;
        readonly Func<string> _robloxFile;

        public SetupViewModel(PageContext ctx, Func<string> robloxFile = null) {
            _ctx = ctx; _robloxFile = robloxFile ?? (() => RobloxSettings.FindFile());
            Speed = new MovementViewModel(ctx);   // the same speed reader as the Movement page
            DoneCommand = new RelayCommand(() => { _ctx.Store.WriteNow("Launcher", "SetupDone", "1", "Launcher", out _); OnPropertyChanged(nameof(Show)); _ctx.Toast("Setup done. You can show it again from Settings.", "ok"); });
            CheckRobloxCommand = new RelayCommand(CheckRoblox);
            _ctx.Store.For("Launcher", "SetupDone", "Launcher").PropertyChanged += (s, e) => OnPropertyChanged(nameof(Show));
            CheckRoblox();
        }

        public bool Show => _ctx.Store.Get("Launcher", "SetupDone", "Launcher") != "1";
        public MovementViewModel Speed { get; }
        public ICommand DoneCommand { get; }
        public ICommand CheckRobloxCommand { get; }

        public string KeysText =>
            "The macro presses Roblox's default keys: W A S D to walk, comma and full stop to turn the camera, Page Up and Page Down to tilt it, I and O to zoom, "
            + "E to use and R to reset. Keep them as they are in Roblox. Start, pause and stop the macro with "
            + Key("StartHotkey", "F1") + ", " + Key("PauseHotkey", "F2") + " and " + Key("StopHotkey", "F3") + " (Settings page).";
        string Key(string k, string d) { var v = _ctx.Store.Get("Settings", k); return string.IsNullOrEmpty(v) ? d : v; }

        // ---- Roblox's own settings file
        string _robloxText = ""; string _robloxKind = "info";
        public string RobloxText { get => _robloxText; private set => Set(ref _robloxText, value); }
        public string RobloxKind { get => _robloxKind; private set => Set(ref _robloxKind, value); }
        public List<RobloxSettingProblem> RobloxProblems { get; private set; } = new List<RobloxSettingProblem>();

        public void CheckRoblox() {
            var f = _robloxFile();
            var p = RobloxSettings.Problems(f);
            RobloxProblems = p ?? new List<RobloxSettingProblem>();
            if (p == null) { RobloxText = "Roblox's settings file was not found. Open Roblox once (the desktop app), then check again."; RobloxKind = "warn"; }
            else if (p.Count == 0) { RobloxText = "Roblox's settings are fine for the macro (camera, movement mode, graphics mode)."; RobloxKind = "ok"; }
            else { RobloxText = "In Roblox's settings (Esc → Settings), change these, then check again:"; RobloxKind = "warn"; }
            OnPropertyChanged(nameof(RobloxProblems));
        }
    }
}
