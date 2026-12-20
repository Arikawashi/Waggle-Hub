// Where the hub and the engine live. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.IO;

namespace WaggleHub.Services {
    /// <summary>The folders the hub uses: the repository (or release) root and its engine folder.</summary>
    public static class Paths {
        public static readonly string Root = FindRoot();
        public static readonly string Engine = Path.Combine(Root, "engine");
        public static readonly string EngineExe = Path.Combine(Engine, @"runtime\AutoHotkey32.exe");
        public static readonly string EngineScript = Path.Combine(Engine, @"core\waggle_engine.ahk");
        public static readonly string Config = Path.Combine(Engine, @"settings\wh_config.ini");
        public static readonly string DebugLog = Path.Combine(Engine, @"settings\debug_log.txt");

        // Walk up from the exe until the folder that holds engine\core\waggle_engine.ahk
        static string FindRoot() {
            var env = Environment.GetEnvironmentVariable("WAGGLE_ROOT");
            if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, @"engine\core\waggle_engine.ahk"))) return env;
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (d != null) {
                if (File.Exists(Path.Combine(d.FullName, @"engine\core\waggle_engine.ahk"))) return d.FullName;
                d = d.Parent;
            }
            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }
}
