// Back up and restore the engine settings folder as one .zip. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace WaggleHub.Services {
    public static class SettingsBackup {
        /// <summary>Zips the settings folder (without offsetcheck\) into zipPath, replacing it.</summary>
        public static void Backup(string settingsDir, string zipPath) {
            var tmp = Path.Combine(Path.GetTempPath(), "waggle-backup-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            try {
                CopyDir(settingsDir, tmp);
                var oc = Path.Combine(tmp, "offsetcheck");
                if (Directory.Exists(oc)) Directory.Delete(oc, true);
                if (File.Exists(zipPath)) File.Delete(zipPath);
                ZipFile.CreateFromDirectory(tmp, zipPath);
            } finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        }

        /// <summary>
        /// Replaces the settings with the zip's: first saves the current folder as safetyZip, refuses a zip without
        /// wh_config.ini, and never writes outside the settings folder. Returns the number of files restored.
        /// </summary>
        public static int Restore(string settingsDir, string zipPath, string safetyZip) {
            using (var zip = ZipFile.OpenRead(zipPath)) {
                if (!zip.Entries.Any(e => e.FullName == "wh_config.ini"))
                    throw new InvalidDataException("This zip has no wh_config.ini, so it is not a Waggle settings backup.");
                Directory.CreateDirectory(Path.GetDirectoryName(safetyZip));
                ZipFile.CreateFromDirectory(settingsDir, safetyZip);
                var root = Path.GetFullPath(settingsDir).TrimEnd('\\') + "\\";
                int n = 0;
                foreach (var e in zip.Entries) {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    var dst = Path.GetFullPath(Path.Combine(settingsDir, e.FullName));
                    if (!dst.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    e.ExtractToFile(dst, true);
                    n++;
                }
                return n;
            }
        }

        static void CopyDir(string src, string dst) {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }
}
