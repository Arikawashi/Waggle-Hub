// Talks to Waggle Engine (AutoHotkey). Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Diagnostics;
using System.IO;

namespace WaggleHub.Services {
    public enum EngineCommand { Start = 1, Pause = 2, Stop = 3, ReadSpeed = 10, TestPath = 11 }

    /// <summary>
    /// Engine protocol, unchanged:
    /// - the engine runs hidden with WAGGLE_HUB=1 (runtime\AutoHotkey32.exe core\waggle_engine.ahk, working folder engine\)
    /// - Start / Pause / Stop = window message 0x5550 with wParam 1 / 2 / 3, posted to the engine's script window
    ///   (class "AutoHotkey", title "...\engine\core\waggle_engine.ahk - AutoHotkey v2...")
    /// </summary>
    public sealed class EngineService {
        public const uint WM_WAGGLE = 0x5550;
        IntPtr _window = IntPtr.Zero;
        DateTime _lastScan = DateTime.MinValue;

        /// <summary>The engine's script window, or zero when the engine is not running. Rescans at most every 3 s.</summary>
        public IntPtr Window {
            get {
                if (_window != IntPtr.Zero && Native.IsWindow(_window)) return _window;
                _window = IntPtr.Zero;
                if ((DateTime.Now - _lastScan).TotalSeconds < 3) return IntPtr.Zero;
                _lastScan = DateTime.Now;
                var prefix = Paths.EngineScript + " - AutoHotkey";
                foreach (var h in Native.WindowsOfClass("AutoHotkey"))
                    if (Native.Title(h).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { _window = h; break; }
                return _window;
            }
        }

        public bool IsRunning { get { return Window != IntPtr.Zero; } }

        public bool Send(EngineCommand cmd) {
            var h = Window;
            return h != IntPtr.Zero && Native.PostMessage(h, WM_WAGGLE, new IntPtr((int)cmd), IntPtr.Zero);
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr h, int flags, System.Text.StringBuilder name, ref int size);

        /// <summary>Closes every AutoHotkey process started from the engine folder (the engine and its helper scripts).</summary>
        public void StopAll() {
            var root = Paths.Engine.TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcesses()) {
                try {
                    if (!p.ProcessName.StartsWith("AutoHotkey", StringComparison.OrdinalIgnoreCase)) continue;
                    var sb = new System.Text.StringBuilder(1024); int n = sb.Capacity;
                    if (QueryFullProcessImageName(p.Handle, 0, sb, ref n) && sb.ToString().StartsWith(root, StringComparison.OrdinalIgnoreCase)) {
                        p.Kill(); p.WaitForExit(3000);
                    }
                } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
                finally { p.Dispose(); }
            }
            _window = IntPtr.Zero; _lastScan = DateTime.MinValue;
        }

        /// <summary>Closes and reopens the engine so it reads every setting again (Restart-MacroWindow).</summary>
        /// <summary>Any AutoHotkey process started from the engine folder (the engine or a helper script).</summary>
        public bool AnyProcess {
            get {
                var root = Paths.Engine.TrimEnd('\\') + "\\";
                foreach (var p in Process.GetProcesses()) {
                    try {
                        if (!p.ProcessName.StartsWith("AutoHotkey", StringComparison.OrdinalIgnoreCase)) continue;
                        var sb = new System.Text.StringBuilder(1024); int n = sb.Capacity;
                        if (QueryFullProcessImageName(p.Handle, 0, sb, ref n) && sb.ToString().StartsWith(root, StringComparison.OrdinalIgnoreCase)) return true;
                    } catch { } finally { p.Dispose(); }
                }
                return false;
            }
        }

        public void Restart() { StopAll(); System.Threading.Thread.Sleep(600); Launch(); }

        /// <summary>Starts the hidden engine if it is not running.</summary>
        public bool Launch() {
            if (IsRunning || !File.Exists(Paths.EngineExe) || !File.Exists(Paths.EngineScript)) return false;
            var psi = new ProcessStartInfo(Paths.EngineExe, "\"" + Paths.EngineScript + "\"") {
                WorkingDirectory = Paths.Engine, UseShellExecute = false
            };
            psi.EnvironmentVariables["WAGGLE_HUB"] = "1";
            Process.Start(psi).Dispose();
            _lastScan = DateTime.MinValue;
            return true;
        }
    }
}
