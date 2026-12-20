// Motion preference (launcher.ini [Launcher] Motion): Full, Reduced or Off. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;

namespace WaggleHub.Services {
    public static class Motion {
        static string _cache;
        /// <summary>Never set: an old "ReduceMotion=1" means Reduced; otherwise Windows' "Show animations" decides (off = Reduced).</summary>
        public static string Get(SettingsStore store) {
            if (_cache != null) return _cache;
            var v = store.Get("Launcher", "Motion", "Launcher");
            if (v == "Full" || v == "Reduced" || v == "Off") return _cache = v;
            if (store.Get("Launcher", "ReduceMotion", "Launcher") == "1") return _cache = "Reduced";
            return _cache = SystemParameters.ClientAreaAnimation ? "Full" : "Reduced";
        }
        /// <summary>A hub option, saved right away (it is not an engine setting).</summary>
        public static void Set(SettingsStore store, string value) {
            store.WriteNow("Launcher", "Motion", value, "Launcher", out _);
            _cache = value;
        }
        public static void Forget() { _cache = null; }

        /// <summary>The preference last read (Full until the hub has read it once).</summary>
        public static string Current => _cache ?? "Full";
        /// <summary>Off: no animation. Reduced: fades only, no movement or size changes. Full: everything.</summary>
        public static bool Animate => Current != "Off";
        public static bool Move => Current == "Full";
    }
}
