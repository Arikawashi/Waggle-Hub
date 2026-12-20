// Gathering presets: the built-in ones (values come from the engine's own per-field defaults) and the three custom
// slots players fill themselves. Copyright (C) Arikawashi. GPL-3.0.
//
// Custom slots use the profile file format (engine\settings\presets\custom1.ini .. custom3.ini) but only ever hold the
// Gather section: saving a slot never reads or writes Discord details, links, hotkeys, the hive slot or movement speed,
// and applying one only fills unsaved Gather changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WaggleHub.Services {
    public sealed class BuiltInPreset {
        public string Id;            // stable id used by Ctrl+K, the self-test and the selected state ("PineTree", ...)
        public string Name;          // shown on the card
        public string Group;         // what it is for: "Recommended", "Long runs", "Quests"
        public string Glyph;
        public bool Recommended;
        public string Description;   // one or two sentences
        public string Usage;         // when to use it
        public string Requirements;  // what it needs from the player
        public string Extra;         // what it changes besides field 1 (shown in the preview)
    }

    public static class Presets {
        /// <summary>Recommended first, then by purpose. All gather Pine Tree with the engine's tuned values and walk home.</summary>
        public static readonly List<BuiltInPreset> BuiltIn = new List<BuiltInPreset> {
            new BuiltInPreset { Id = "PineTree", Name = "Pine Tree — Recommended", Group = "Recommended", Glyph = "\uE734", Recommended = true,
                Description = "A suggested starting setup for Pine Tree Forest: the engine's tuned pattern and limits for this field, walking back to your hive.",
                Usage = "Everyday honey making. Start here, then adjust the time and bag limit to how fast your hive fills its bags.",
                Requirements = "Hive slot and movement speed set on Settings. Pine Tree is a blue field, so blue-heavy hives get the most from it; results depend on your bees, gear and speed.",
                Extra = "Fields 2 and 3 off." },
            new BuiltInPreset { Id = "Overnight", Name = "Pine Tree — Overnight AFK", Group = "Long runs", Glyph = "\uE708",
                Description = "The recommended Pine Tree setup with quests off and safety options on, for long runs while you are away.",
                Usage = "Leaving the macro on for hours or overnight.",
                Requirements = "A Discord webhook if you want the error alerts. Keep a wide (landscape) monitor on: the walk home pauses on a tall screen.",
                Extra = "Fields 2 and 3 off · quests off · public server if your private one fails · Discord alerts on errors." },
            new BuiltInPreset { Id = "Quests", Name = "Pine Tree — Quest grinding", Group = "Quests", Glyph = "\uE9D5",
                Description = "Gathers Pine Tree between quests and turns on the bear and Honey Bee quests, with 5-minute quest gathers.",
                Usage = "Working through Black Bear, Brown Bear, Bucko, Riley, Polar and Honey Bee quests.",
                Requirements = "The quest givers unlocked on your account.",
                Extra = "Fields 2 and 3 off · Black, Brown, Bucko, Riley, Polar and Honey Bee quests on · quest gathers 5 minutes, walking home." } };

        public static BuiltInPreset Find(string id) => BuiltIn.FirstOrDefault(p => p.Id == id);

        static readonly string[] Quests = { "BlackQuestCheck", "BrownQuestCheck", "BuckoQuestCheck", "RileyQuestCheck", "PolarQuestCheck", "HoneyQuestCheck" };

        /// <summary>The values a built-in preset loads, as "section|key" -> value, in order. Presets always walk home.</summary>
        public static List<KeyValuePair<string, string>> Values(string id) {
            var v = new List<KeyValuePair<string, string>>();
            void Put(string key, string val) { var i = v.FindIndex(p => p.Key == key); var kv = new KeyValuePair<string, string>(key, val); if (i >= 0) v[i] = kv; else v.Add(kv); }
            Put("Gather|FieldName1", "Pine Tree");
            if (FieldData.Defaults.TryGetValue("Pine Tree", out var pine))
                foreach (var k in new[] { "pattern", "size", "width", "camera", "turns", "sprinkler", "distance", "percent", "gathertime", "drift", "shiftlock", "invertFB", "invertLR" })
                    if (pine.TryGetValue(k, out var val)) Put($"Gather|{FieldData.Map[k]}1", val);
            Put("Gather|FieldReturnType1", "Walk");
            Put("Gather|FieldName2", "None"); Put("Gather|FieldName3", "None");
            if (id == "Overnight") { foreach (var q in Quests) Put("Quests|" + q, "0"); Put("Settings|PublicFallback", "1"); Put("Status|criticalCheck", "1"); }
            if (id == "Quests") { foreach (var q in Quests) Put("Quests|" + q, "1"); Put("Quests|QuestGatherMins", "5"); Put("Quests|QuestGatherReturnBy", "Walk"); }
            return v;
        }

        /// <summary>Field 1 of a set of values, in the order a player reads it.</summary>
        public static PresetPreview Preview(IDictionary<string, string> values) {
            string G(string key) => values.TryGetValue("Gather|" + key + "1", out var x) ? x : "";
            var p = new PresetPreview { Field = G("FieldName"), Pattern = G("FieldPattern"), Size = G("FieldPatternSize"), Width = G("FieldPatternReps"),
                Minutes = G("FieldUntilMins"), BagPercent = G("FieldUntilPack"), Return = G("FieldReturnType"), Sprinkler = G("FieldSprinklerLoc") };
            int more = 0;
            foreach (var n in new[] { "2", "3" }) if (values.TryGetValue("Gather|FieldName" + n, out var f) && f != "" && f != "None") more++;
            p.MoreFields = more;
            return p;
        }
    }

    public sealed class PresetPreview {
        // properties, not fields: the cards bind to them
        public string Field { get; set; } = "";
        public string Pattern { get; set; } = "";
        public string Size { get; set; } = "";
        public string Width { get; set; } = "";
        public string Minutes { get; set; } = "";
        public string BagPercent { get; set; } = "";
        public string Return { get; set; } = "";
        public string Sprinkler { get; set; } = "";
        public int MoreFields { get; set; }
        /// <summary>"CornerXSnake · M × 3 · 10 min · 95% bag · Walk"</summary>
        public string Summary {
            get {
                var parts = new List<string>();
                if (Pattern != "") parts.Add(Pattern);
                if (Size != "") parts.Add(Width != "" ? $"{Size} × {Width}" : Size);
                if (Minutes != "") parts.Add(Minutes + " min");
                if (BagPercent != "") parts.Add(BagPercent + "% bag");
                if (Return != "") parts.Add(Return);
                return string.Join(" · ", parts);
            }
        }
    }

    /// <summary>One custom preset slot as stored on disk.</summary>
    public sealed class CustomPreset {
        public int Slot;
        public string Name = "", Description = "", Saved = "";
        public Dictionary<string, string> Values = new Dictionary<string, string>();
        public bool IsEmpty => Values.Count == 0;
    }

    /// <summary>The three free custom slots, in engine\settings\presets. Gather settings only.</summary>
    public sealed class CustomPresets {
        public const int Count = 3;
        readonly Profiles _format;
        public string Dir { get; }
        /// <summary>The self-test clears its temporary slots for good instead of filling the Recycle Bin.</summary>
        public bool UseRecycleBin = true;

        public CustomPresets(SettingsStore store, string dir = null) {
            Dir = dir ?? Path.Combine(Paths.Engine, @"settings\presets");
            _format = new Profiles(store, Dir);
        }

        public string FileFor(int slot) {
            if (slot < 1 || slot > Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(Dir, $"custom{slot}.ini");
        }

        /// <summary>The Gather settings as shown now (unsaved changes included).</summary>
        public Dictionary<string, string> Current() =>
            _format.Keys().Where(id => id.StartsWith("Gather|", StringComparison.Ordinal)).ToDictionary(id => id, id => { var p = id.Split('|'); return _format.StoreGet(p[0], p[1]); });

        public CustomPreset Read(int slot) {
            var c = new CustomPreset { Slot = slot };
            var f = FileFor(slot);
            if (!File.Exists(f)) return c;
            try {
                var p = _format.Read(f);
                c.Name = p.Name; c.Description = p.Description ?? ""; c.Saved = p.Saved;
                foreach (var kv in p.Values) if (kv.Key.StartsWith("Gather|", StringComparison.Ordinal)) c.Values[kv.Key] = kv.Value;
            } catch { }   // an unreadable slot shows as empty; the file stays for the player to look at
            if (c.Values.Count == 0) c.Name = "";
            return c;
        }

        public List<CustomPreset> All() => Enumerable.Range(1, Count).Select(Read).ToList();

        /// <summary>Writes the slot. values == null saves the current Gather settings.</summary>
        public CustomPreset Write(int slot, string name, string description, Dictionary<string, string> values = null) {
            name = (name ?? "").Trim();
            if (name == "") name = "Custom Preset " + slot;
            values = (values ?? Current()).Where(kv => kv.Key.StartsWith("Gather|", StringComparison.Ordinal)).ToDictionary(kv => kv.Key, kv => kv.Value);
            if (values.Count == 0) throw new InvalidOperationException("There are no gathering settings to save.");
            _format.Write(name, values, FileFor(slot), (description ?? "").Trim(), "Waggle Hub custom gathering preset. It holds only Gather settings.");
            return Read(slot);
        }

        /// <summary>Clearing sends the slot's file to the Recycle Bin, so it can be brought back.</summary>
        public void Clear(int slot) {
            var f = FileFor(slot);
            if (File.Exists(f) && !UseRecycleBin) { File.Delete(f); return; }
            if (File.Exists(f)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }

        /// <summary>Loads a slot's Gather settings as unsaved changes; returns how many settings now differ from the saved ones.</summary>
        public int Apply(CustomPreset c) {
            var p = new Profile { Name = c.Name };
            foreach (var kv in c.Values) p.Values[kv.Key] = kv.Value;
            return _format.Use(p);
        }
    }
}
