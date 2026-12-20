// Makes the theme's own animations (hover, press, switches, expanders, tabs) follow the Motion preference.
// The compiled theme is used as it is for Full. For Reduced or Off the theme's text (kept in the program as a
// resource) is read again once at start-up with durations changed, and replaces the compiled one before any
// window is made: Reduced keeps fades and colour changes but makes movement, scaling and rotation instant;
// Off makes every animation instant. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;

namespace WaggleHub.Services {
    public static class ThemeMotion {
        const string ResourceName = "WaggleHub.Themes.Theme.xaml";

        /// <summary>The theme's XAML with durations changed for this motion preference (unchanged for Full).</summary>
        public static string Adjust(string xaml, string motion) {
            if (motion == "Off") return Regex.Replace(xaml, @"Duration=""0:0:0\.\d+""", @"Duration=""0:0:0""");
            if (motion != "Reduced") return xaml;
            // an animation of a position, a scale or an angle: instant; opacity and colour fades stay
            return Regex.Replace(xaml, @"<DoubleAnimation\b[^>]*TargetProperty=""(X|Y|ScaleX|ScaleY|Angle)""[^>]*>",
                m => Regex.Replace(m.Value, @"Duration=""0:0:0\.\d+""", @"Duration=""0:0:0"""));
        }

        /// <summary>Called once at start-up, before the first window. Full: nothing to do.</summary>
        public static void Apply(Application app, string motion) {
            if (motion != "Reduced" && motion != "Off") return;
            try {
                string text;
                using (var s = typeof(ThemeMotion).Assembly.GetManifestResourceStream(ResourceName))
                using (var r = new StreamReader(s)) text = r.ReadToEnd();
                var dict = (ResourceDictionary)XamlReader.Parse(Adjust(text, motion));
                var merged = app.Resources.MergedDictionaries;
                int i = 0;
                for (; i < merged.Count; i++) if (merged[i].Source != null && merged[i].Source.OriginalString.EndsWith("Theme.xaml", StringComparison.OrdinalIgnoreCase)) break;
                if (i < merged.Count) merged[i] = dict; else merged.Insert(0, dict);
                App.Log("Motion " + motion + ": theme animations adjusted");
            } catch (Exception ex) {
                App.Log("Motion " + motion + ": could not adjust the theme animations (" + ex.Message + "); they stay as they are");
            }
        }
    }
}
