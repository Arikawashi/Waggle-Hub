// Built-in presets and profiles, loaded as unsaved changes. Used by the preset cards, Home and Ctrl+K. Copyright (C) Arikawashi. GPL-3.0.
using System.Collections.Generic;
using System.Linq;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class SetupItem { public string Kind { get; set; } public string Name { get; set; } public string Label { get; set; } public override string ToString() => Label; }

    public static class Setups {
        /// <summary>Raised when a profile was saved, renamed, copied or deleted, so every list shows it.</summary>
        public static event System.Action ProfilesChanged;
        public static void RaiseProfilesChanged() => ProfilesChanged?.Invoke();

        /// <summary>The built-in presets (Services\Presets.cs), for Ctrl+K.</summary>
        public static readonly List<PresetRow> Presets = Services.Presets.BuiltIn.Select(p => new PresetRow { Name = p.Id, Label = p.Name, Glyph = p.Glyph, Help = p.Description }).ToList();

        /// <summary>Presets first, then "Profile: name" for each saved profile.</summary>
        public static List<SetupItem> Items(Profiles profiles, bool presets = true) {
            var list = presets ? Presets.Select(p => new SetupItem { Kind = "preset", Name = p.Name, Label = p.Label }).ToList() : new List<SetupItem>();
            list.AddRange(profiles.All().Select(p => new SetupItem { Kind = "profile", Name = p.Name, Label = "Profile: " + p.Name }));
            return list;
        }

        public static string Help(Profiles profiles, SetupItem s) {
            if (s == null) return "";
            if (s.Kind == "preset") return Presets.First(p => p.Name == s.Name).Help;
            var p = profiles.Find(s.Name);
            return p != null ? $"Your profile, saved {p.Saved}: {p.Values.Count} settings." : "This profile is gone.";
        }

        /// <summary>Loads a preset or profile as unsaved changes; never while the macro runs. Returns false when nothing was loaded.</summary>
        public static bool Use(PageContext ctx, Profiles profiles, string kind, string name) {
            if (ctx.Locked) { ctx.Toast("Stop the macro first: settings are locked while it runs.", "warn"); return false; }
            var s = ctx.Store;
            if (kind == "preset") {
                foreach (var kv in Services.Presets.Values(name)) { var a = kv.Key.Split('|'); s.Set(a[0], a[1], kv.Value); }
                var label = Presets.First(p => p.Name == name).Label;
                ctx.Toast(s.PendingCount > 0 ? $"Loaded '{label}': {s.PendingCount} unsaved change(s). Save to keep them." : $"'{label}' is already your setup.", "ok");
                return true;
            }
            var pr = profiles.Find(name);
            if (pr == null) { ctx.Toast($"The profile '{name}' was not found.", "warn"); return false; }
            int n = profiles.Use(pr);
            ctx.Toast(n > 0 ? $"Loaded '{pr.Name}': {n} unsaved change(s). Save to keep them." : $"'{pr.Name}' is already your setup.", "ok");
            return true;
        }
    }
}
