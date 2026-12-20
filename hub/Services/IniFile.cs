// The engine's INI files, through the same Windows API the engine uses (keeps the file format intact). Copyright (C) Arikawashi. GPL-3.0.
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace WaggleHub.Services {
    public sealed class IniFile {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPrivateProfileString(string section, string key, string def, StringBuilder buf, int size, string file);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool WritePrivateProfileString(string section, string key, string value, string file);

        /// <summary>Returned by Read when the key is not in the file.</summary>
        public const string Missing = "\u0001";

        public string FilePath { get; }
        public IniFile(string path) { FilePath = path; }

        public string Read(string section, string key, string def = Missing) {
            var sb = new StringBuilder(4096);
            GetPrivateProfileString(section, key, def, sb, sb.Capacity, FilePath);
            return sb.ToString();
        }

        public string Get(string section, string key, string def = "") => Read(section, key, def);

        public double GetNumber(string section, string key, double def = 0) =>
            double.TryParse(Read(section, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

        public bool Write(string section, string key, string value) => WritePrivateProfileString(section, key, value, FilePath);
    }
}
