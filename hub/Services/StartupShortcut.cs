// "Open with Windows": a shortcut in the user's Startup folder that opens Waggle Hub with -AutoStart.
// It points at the app launcher, Waggle Hub.exe (or the hub program
// itself if the launcher is missing), so no console window flashes at sign-in. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.IO;

namespace WaggleHub.Services {
    public static class StartupShortcut {
        public static string Link => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Waggle Hub.lnk");
        public static bool Exists => File.Exists(Link);

        static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));

        /// <summary>Waggle Hub.exe, or the hub program itself when the launcher is missing.</summary>
        static string Target() {
            var exe = Path.Combine(Paths.Root, "Waggle Hub.exe");
            return File.Exists(exe) ? exe : Path.Combine(Paths.Root, @"app\WaggleHub.Hub.exe");
        }

        public static void Set(bool on, string link = null) {
            link = link ?? Link;
            if (!on) { if (File.Exists(link)) File.Delete(link); return; }
            var l = Shell().CreateShortcut(link);
            l.TargetPath = Target(); l.Arguments = "-AutoStart";
            l.WorkingDirectory = Paths.Root;
            var ico = Path.Combine(Paths.Root, @"assets\icon.ico"); if (File.Exists(ico)) l.IconLocation = ico;
            l.Description = "Waggle Hub";
            l.Save();
        }

        /// <summary>Keeps an existing shortcut pointing at this copy of the hub (after the folder was moved). Returns true when it was changed.</summary>
        public static bool Sync(string link = null) {
            link = link ?? Link;
            if (!File.Exists(link)) return false;
            try {
                var l = Shell().CreateShortcut(link);
                // an older shortcut (to another folder, or to the removed WaggleHub.vbs) is pointed at this copy
                if (string.Equals((string)l.TargetPath, Target(), StringComparison.OrdinalIgnoreCase)) return false;
                Set(true, link);
                App.Log("Startup shortcut updated to this folder");
                return true;
            } catch { return false; }
        }
    }
}
