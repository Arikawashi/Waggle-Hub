// Field names, patterns and the engine's recommended per-field setups. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WaggleHub.Services {
    public static class FieldData {
        public static readonly string[] Fields = { "Sunflower", "Dandelion", "Mushroom", "Blue Flower", "Clover", "Spider", "Strawberry", "Bamboo", "Pineapple", "Stump", "Cactus", "Pumpkin", "Pine Tree", "Rose", "Mountain Top", "Coconut", "Pepper" };
        public static readonly string[] SprinklerSpots = { "Upper Left", "Upper", "Upper Right", "Left", "Center", "Right", "Lower Left", "Lower", "Lower Right" };

        /// <summary>Recommended setup key -> engine setting name (+ field number).</summary>
        public static readonly Dictionary<string, string> Map = new Dictionary<string, string> {
            ["pattern"] = "FieldPattern", ["size"] = "FieldPatternSize", ["width"] = "FieldPatternReps", ["camera"] = "FieldRotateDirection", ["turns"] = "FieldRotateTimes",
            ["sprinkler"] = "FieldSprinklerLoc", ["distance"] = "FieldSprinklerDist", ["percent"] = "FieldUntilPack", ["gathertime"] = "FieldUntilMins", ["convert"] = "FieldReturnType",
            ["drift"] = "FieldDriftCheck", ["shiftlock"] = "FieldPatternShift", ["invertFB"] = "FieldPatternInvertFB", ["invertLR"] = "FieldPatternInvertLR" };

        static List<string> _patterns;
        public static List<string> Patterns => _patterns ?? (_patterns = Directory.Exists(Path.Combine(Paths.Engine, @"navigation\patterns"))
            ? Directory.GetFiles(Path.Combine(Paths.Engine, @"navigation\patterns"), "*.ahk").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
            : new List<string>());

        static Dictionary<string, Dictionary<string, string>> _defaults;
        /// <summary>FieldDefault["Pine Tree"] := Map("pattern", "CornerXSnake", "size", "M", ...) from waggle_engine.ahk.</summary>
        public static Dictionary<string, Dictionary<string, string>> Defaults => _defaults ?? (_defaults = ReadDefaults(Paths.EngineScript));

        public static Dictionary<string, Dictionary<string, string>> ReadDefaults(string script) {
            var map = new Dictionary<string, Dictionary<string, string>>();
            if (!File.Exists(script)) return map;
            var src = File.ReadAllText(script);
            foreach (Match m in Regex.Matches(src, "FieldDefault\\[\"([^\"]+)\"\\]\\s*:=\\s*Map\\(([\\s\\S]*?)\\)\\r?\\n")) {
                var d = new Dictionary<string, string>();
                foreach (Match kv in Regex.Matches(m.Groups[2].Value, "\"(\\w+)\"\\s*,\\s*(\"([^\"]*)\"|-?\\d+)"))
                    d[kv.Groups[1].Value] = kv.Groups[3].Success ? kv.Groups[3].Value : kv.Groups[2].Value;
                map[m.Groups[1].Value] = d;
            }
            return map;
        }
    }
}
