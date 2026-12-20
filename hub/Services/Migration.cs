// Carries an older install over at start-up, once, before anything reads the settings:
//   - settings from before the rename (nm_config.ini) become wh_config.ini, so nothing is lost;
//   - routes and patterns moved to engine\navigation: a player's own files left in the old paths\ and patterns\
//     folders move there, never over a newer file with the same name; an emptied old folder is removed.
// Copyright (C) Arikawashi. GPL-3.0.
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WaggleHub.Services {
    public static class Migration {
        /// <summary>Returns what was carried over, in words (empty when there was nothing to do).</summary>
        public static List<string> Run(string engineDir) {
            var done = new List<string>();
            var oldCfg = Path.Combine(engineDir, @"settings\nm_config.ini"); var newCfg = Path.Combine(engineDir, @"settings\wh_config.ini");
            if (File.Exists(oldCfg) && !File.Exists(newCfg)) { File.Move(oldCfg, newCfg); done.Add("nm_config.ini -> wh_config.ini"); }
            foreach (var nav in new[] { "paths", "patterns" }) {
                var old = Path.Combine(engineDir, nav); var now = Path.Combine(engineDir, "navigation", nav);
                if (!Directory.Exists(old) || !Directory.Exists(now)) continue;
                foreach (var f in Directory.GetFiles(old, "*.ahk")) {
                    var dst = Path.Combine(now, Path.GetFileName(f));
                    if (File.Exists(dst)) continue;
                    File.Move(f, dst); done.Add($"{nav}\\{Path.GetFileName(f)} -> navigation\\{nav}");
                }
                if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old);
            }
            return done;
        }
    }
}
