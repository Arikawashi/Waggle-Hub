// Version and the creator's links, in one place. Copyright (C) Arikawashi. GPL-3.0.
namespace WaggleHub.Services {
    public static class AppInfo {
        /// <summary>What the app shows, e.g. "0.5 BETA" (config\version.json "label").</summary>
        public const string Version = BuildInfo.Label;
        public const string EngineVersion = BuildInfo.EngineVersion;
        public const string Channel = BuildInfo.Channel;
        /// <summary>"Developer" or "Public" (hub\build.ps1 -Edition).</summary>
        public const string Edition = BuildInfo.Edition;
#if PUBLIC
        public const bool IsDeveloper = false;
#else
        public const bool IsDeveloper = true;
#endif
        /// <summary>The public GitHub repository (releases, source, issues).</summary>
        public const string Repository = "https://github.com/Arikawashi/Waggle-Hub";
        public const string Issues = Repository + "/issues";
        public const string Creator = "Arikawashi";
        public const string DiscordInvite = "https://discord.gg/QcXrSQuEqB";
        public const string RobloxProfile = "https://www.roblox.com/users/9413921340/profile";
        public const string GitHub = "https://github.com/Arikawashi";
    }
}
