// Pre-flight checks. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

namespace WaggleHub.Services {
    public sealed class Check {
        public string Name, State, Detail, Fix;   // State: ok / fail / info / skip
        public Check(string n, string s, string d, string f) { Name = n; State = s; Detail = d; Fix = f; }
    }

    public sealed class RobloxWindow {
        public int Pid; public IntPtr Hwnd;
        public static RobloxWindow Find() {
            foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta")) {
                try { if (p.MainWindowHandle != IntPtr.Zero) return new RobloxWindow { Pid = p.Id, Hwnd = p.MainWindowHandle }; }
                finally { p.Dispose(); }
            }
            return null;
        }
    }

    public static class Preflight {
        public static List<Check> Run(SettingsStore config, out bool screenReadable) {
            var list = new List<Check>();
            screenReadable = false;
            var rb = RobloxWindow.Find();
            if (rb == null) {
                list.Add(new Check("Roblox found", "fail", "Roblox is not open on this PC.", "Open Bee Swarm Simulator in Roblox."));
                list.Add(new Check("Screen readable", "skip", "Needs Roblox open.", ""));
                list.Add(new Check("Nothing covering the game", "skip", "Needs Roblox open.", ""));
            } else {
                list.Add(new Check("Roblox found", "ok", "Window found (process " + rb.Pid + ").", ""));
                bool min = Native.IsIconic(rb.Hwnd);
                var r = Native.ClientRect(rb.Hwnd);
                if (!min && r != null && r[2] >= 200) {
                    if (r[2] < r[3]) list.Add(new Check("Wide game window", "fail", "Roblox is on a tall screen (" + r[2] + " x " + r[3] + ").", "Move Roblox to your wide monitor (or turn it on). The engine also refuses to start like this."));
                    else if (r[2] < 1280) list.Add(new Check("Wide game window", "info", "Roblox is " + r[2] + " x " + r[3] + ".", "Small windows can make pictures harder to find; full screen on a 1920 x 1080 monitor works best."));
                    else list.Add(new Check("Wide game window", "ok", r[2] + " x " + r[3] + ".", ""));
                }
                if (min || r == null || r[2] < 200) {
                    list.Add(new Check("Screen readable", "fail", "Roblox is minimised.", "Restore the Roblox window."));
                    list.Add(new Check("Nothing covering the game", "fail", "Roblox is minimised.", "Restore the Roblox window."));
                } else {
                    int off = -1; bool got = false;
                    if (!Native.IsHungAppWindow(rb.Hwnd)) {
                        using (var full = Native.CaptureWindow(rb.Hwnd)) {
                            if (full != null) {
                                got = true;
                                int x = Math.Min(full.Width / 2, full.Width - 60);
                                using (var crop = full.Clone(new Rectangle(x, 0, 60, Math.Min(100, full.Height)), full.PixelFormat)) off = Native.FindPollenOffset(crop);
                            }
                        }
                    }
                    if (off >= 0) { screenReadable = true; list.Add(new Check("Screen readable", "ok", "Honey/Pollen bar found (offset " + off + ").", "")); }
                    else if (!got) list.Add(new Check("Screen readable", "fail", "Could not take a picture of the Roblox window.", "Restore Roblox and try again."));
                    else list.Add(new Check("Screen readable", "fail", "The Honey/Pollen bar at the top of the game was not found. Roblox may be disconnected, still loading, or showing a menu.", "Look at the live view on Home: reconnect, wait for the game to load, or close the open menu."));

                    var pts = new[] { new[] { 0.5, 0.05 }, new[] { 0.5, 0.5 }, new[] { 0.15, 0.85 }, new[] { 0.85, 0.85 }, new[] { 0.85, 0.15 } };
                    int covered = 0; var owners = new List<string>();
                    uint me = (uint)Process.GetCurrentProcess().Id;
                    foreach (var p in pts) {
                        uint owner = Native.ProcessAtPoint(r[0] + (int)(r[2] * p[0]), r[1] + (int)(r[3] * p[1]));
                        if (owner == rb.Pid) continue;
                        covered++;
                        var n = owner == me ? "Waggle Hub" : CoverName(owner);
                        if (!owners.Contains(n)) owners.Add(n);
                    }
                    if (covered == 0) list.Add(new Check("Nothing covering the game", "ok", "Roblox is on top.", ""));
                    else {
                        var who = string.Join(", ", owners);
                        var fix = owners.Contains("Waggle Hub") ? "Normal while you look at Waggle Hub: Start brings Roblox to the front by itself. Otherwise move or close: " + who + "." : "Move or close " + who + ", or bring Roblox to the front.";
                        list.Add(new Check("Nothing covering the game", "fail", "Covered by " + who + " (" + covered + " of 5 test points).", fix));
                    }
                }
            }
            list.Add(new Check("English language", "info", "Can't be checked automatically.", "In Roblox settings, set the language to English."));

            double slot = config.GetNumber("Settings", "HiveSlot", 0);
            if (slot >= 1 && slot <= 6) list.Add(new Check("Hive slot set", "ok", "Slot " + slot + " (make sure it is your hive).", ""));
            else list.Add(new Check("Hive slot set", "fail", "No valid hive slot (1-6).", "Set it on the Movement page."));

            const string speedFix = "In Bee Swarm open Settings (gear, top left), scroll to Character Stats and read \"Movespeed\" with no speed buffs active. Put that number on the Movement page.";
            if (config.GetNumber("Settings", "MoveSpeedNum", 0) <= 0) list.Add(new Check("Movement speed", "fail", "No movement speed set.", speedFix));
            else list.Add(new Check("Movement speed", "info", "Set to " + config.Get("Settings", "MoveSpeedNum") + ". It must match the game exactly, or the walk back misses the hive.", speedFix));
            if (BoostAdvice.NothingBoosts(config))
                list.Add(new Check("Field boosts", "info", "No field booster, hotbar item or auto field boost is set.", "Boost page: use the " + BoostAdvice.BoosterFor(config.Get("Gather", "FieldName1")) + " Field Booster, and hotbar items while gathering."));
            return list;
        }

        static string CoverName(uint pid) {
            if (pid == 0) return "nothing (off screen)";
            try {
                using (var p = Process.GetProcessById((int)pid)) {
                    switch (p.ProcessName.ToLowerInvariant()) {
                        case "explorer": return "the Windows taskbar or desktop";
                        case "discord": return "Discord";
                        case "chrome": return "Google Chrome";
                        case "msedge": return "Microsoft Edge";
                        case "claude": return "the Claude app";
                        case "code": return "Visual Studio Code";
                        case "obs64": return "OBS Studio";
                        case "steamwebhelper": return "Steam";
                    }
                    return string.IsNullOrEmpty(p.MainWindowTitle) ? p.ProcessName : p.ProcessName + " (" + p.MainWindowTitle + ")";
                }
            } catch (ArgumentException) { return "an unknown window (process " + pid + ")"; }
        }
    }
}
