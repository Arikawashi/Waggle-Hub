// Reads Roblox's own settings file (%LOCALAPPDATA%\Roblox\GlobalBasicSettings_*.xml) for the settings that break the
// macro's walking and camera. The same "must not be set" rules as the engine's nm_MsgBoxIncorrectRobloxSettings.
// Only reads; Roblox writes this file itself. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WaggleHub.Services {
    public sealed class RobloxSettingProblem { public string Fix { get; set; } }

    public static class RobloxSettings {
        static readonly (string Text, string Fix)[] Wrong = {
            ("\"CameraYInverted\">true", "Turn off Inverted Camera"),
            ("\"OnScreenProfilerEnabled\">true", "Turn off the Microprofiler"),
            ("\"ComputerCameraMovementMode\">2", "Set Camera Mode to Classic"),
            ("\"ComputerMovementMode\">2", "Set Movement Mode to Keyboard"),
            ("\"GraphicsQualityLevel\">0", "Switch Graphics Mode to Manual"),
        };

        /// <summary>The settings file of the Roblox player (not Studio), or null when there is none.</summary>
        public static string FindFile(string localAppData = null) {
            var dir = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, "GlobalBasicSettings_*.xml").Where(f => f.IndexOf("Studio", StringComparison.OrdinalIgnoreCase) < 0).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null; }
            catch { return null; }
        }

        /// <summary>What to change in Roblox; empty when nothing; null when the file could not be read.</summary>
        public static List<RobloxSettingProblem> Problems(string file) {
            if (file == null) return null;
            string xml;
            try { using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs)) xml = r.ReadToEnd(); }
            catch { return null; }
            return Wrong.Where(w => xml.Contains(w.Text)).Select(w => new RobloxSettingProblem { Fix = w.Fix }).ToList();
        }
    }
}
