// Time wording shared by the pages. Copyright (C) Arikawashi. GPL-3.0.
using System;

namespace WaggleHub.Services {
    public static class Format {
        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>A unix time as "never", "just now", "42 s ago", "5 min ago", "3h 07m ago" or "2 d ago".</summary>
        public static string Ago(string unix, long? now = null) {
            if (!long.TryParse(unix, out var n) || n <= 1) return "never";
            long d = (now ?? Now) - n;
            if (d < 0) return "just now";
            if (d < 60) return d + " s ago";
            if (d < 3600) return (int)Math.Round(d / 60.0, MidpointRounding.ToEven) + " min ago";
            if (d < 86400) return $"{d / 3600}h {(int)Math.Round((d % 3600) / 60.0, MidpointRounding.ToEven):00}m ago";
            return (int)Math.Round(d / 86400.0, MidpointRounding.ToEven) + " d ago";
        }

        /// <summary>Seconds as "2d 3h", "3h 05m", "12 min" or "40 s".</summary>
        public static string Span(double sec) {
            sec = Math.Max(0, Math.Floor(sec));
            if (sec >= 86400) return $"{(int)Math.Floor(sec / 86400)}d {(int)Math.Floor(sec % 86400 / 3600)}h";
            if (sec >= 3600) return $"{(int)Math.Floor(sec / 3600)}h {(int)Math.Floor(sec % 3600 / 60):00}m";
            if (sec >= 60) return (int)Math.Ceiling(sec / 60) + " min";
            return (int)sec + " s";
        }
    }
}
