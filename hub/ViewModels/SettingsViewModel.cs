// Settings page. The rows bind straight to settings in XAML; this holds the hub-only parts. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class SettingsViewModel : ObservableObject {
        readonly SettingsStore _store;
        readonly Action<string, string> _toast;
        readonly Func<bool> _locked;

        public System.Windows.Input.ICommand ShowSetupCommand { get; }
        /// <summary>Opens Home, where the setup card shows again.</summary>
        public Action ShowSetup;
        public SettingsViewModel(SettingsStore store, Action<string, string> toast, Func<bool> locked) {
            _store = store; _toast = toast; _locked = locked;
            BackupCommand = new RelayCommand(Backup);
            ShowSetupCommand = new RelayCommand(() => { store.WriteNow("Launcher", "SetupDone", "0", "Launcher", out _); ShowSetup?.Invoke(); });
            RestoreCommand = new RelayCommand(Restore);
            OpenSettingsFolderCommand = new RelayCommand(() => Process.Start("explorer.exe", "\"" + SettingsDir + "\"")?.Dispose());
        }

        public static string SettingsDir => Path.Combine(Paths.Engine, "settings");
        public const string Hotkeys = "F1|F2|F3|F4|F5|F6|F7|F8|F9|F10|F11|F12";
        public const string ReconnectIntervals = "Off=|1 hour(s)=1|2 hour(s)=2|3 hour(s)=3|4 hour(s)=4|6 hour(s)=6|8 hour(s)=8|12 hour(s)=12|24 hour(s)=24";

        /// <summary>Motion: a hub option in launcher.ini, saved right away (not part of Save / Discard).</summary>
        public string MotionPref {
            get => Motion.Get(_store);
            set {
                var old = Motion.Get(_store);
                if (value == null || value == old) return;
                Motion.Set(_store, value);
                OnPropertyChanged();
                if ((old == "Off") != (value == "Off")) _toast("Motion saved. Hover and switch effects follow after Waggle Hub is reopened.", "info");
            }
        }

        public ICommand BackupCommand { get; }
        public ICommand RestoreCommand { get; }
        public ICommand OpenSettingsFolderCommand { get; }

        void Backup() {
            var dlg = new SaveFileDialog { FileName = $"Waggle settings {DateTime.Now:yyyy-MM-dd HHmm}.zip", Filter = "Zip file (*.zip)|*.zip" };
            if (dlg.ShowDialog(Application.Current.MainWindow) != true) return;
            try { SettingsBackup.Backup(SettingsDir, dlg.FileName); _toast($"Backed up to {Path.GetFileName(dlg.FileName)}.", "ok"); }
            catch (Exception ex) { _toast("Backup failed: " + ex.Message, "error"); }
        }

        void Restore() {
            if (_locked()) { _toast("Stop the macro first.", "warn"); return; }
            var dlg = new OpenFileDialog { Filter = "Zip file (*.zip)|*.zip" };
            if (dlg.ShowDialog(Application.Current.MainWindow) != true) return;
            if (MessageBox.Show(Application.Current.MainWindow, $"Replace your current settings with the ones in {Path.GetFileName(dlg.FileName)}?\n\nA copy of your current settings is saved first.",
                    "Waggle Hub", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try {
                var safe = Path.Combine(Paths.Root, "automation", $"settings before restore {DateTime.Now:yyyy-MM-dd HHmmss}.zip");
                SettingsBackup.Restore(SettingsDir, dlg.FileName, safe);
                _store.Discard();
                if (_store.EngineOpen()) _store.RestartEngine();
                _toast("Settings restored.", "ok");
            } catch (Exception ex) { _toast("Restore failed: " + ex.Message, "error"); }
        }
    }
}
