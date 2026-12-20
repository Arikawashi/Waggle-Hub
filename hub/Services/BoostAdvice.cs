// "Nothing boosts the field": no field booster, no hotbar item and no auto field boost is set. Shown on the Boost page
// and as an info row in the pre-flight check (the 7.8-hour run of 2026-12-19 used none). Copyright (C) Arikawashi. GPL-3.0.
using System.Linq;

namespace WaggleHub.Services {
    public static class BoostAdvice {
        static readonly string[] Blue = { "Pine Tree", "Bamboo", "Blue Flower" };
        static readonly string[] Red = { "Rose", "Strawberry", "Mushroom", "Pepper" };

        public static bool NothingBoosts(SettingsStore s) =>
            Enumerable.Range(1, 3).All(i => Off(s.Get("Boost", "FieldBooster" + i)))
            && Enumerable.Range(2, 6).All(i => Off(s.Get("Boost", "HotbarWhile" + i), "Never"))
            && s.Get("Boost", "AutoFieldBoostActive") != "1";

        static bool Off(string v, string off = "None") => string.IsNullOrEmpty(v) || v == off;

        /// <summary>The field booster that boosts field 1: Blue for blue fields, Red for red ones, else Mountain.</summary>
        public static string BoosterFor(string field) => Blue.Contains(field) ? "Blue" : Red.Contains(field) ? "Red" : "Mountain";

        public static string Text(SettingsStore s) {
            var field = s.Get("Gather", "FieldName1");
            var b = BoosterFor(field);
            var items = b == "Blue" ? "Glitter, Blue Extract and Glue" : b == "Red" ? "Glitter, Red Extract and Glue" : "Glitter and Glue";
            return $"Nothing boosts your field: no field booster, no hotbar item and no auto field boost is set. For {field}, the free {b} Field Booster (every 45 minutes) helps most; "
                 + $"{items} on the hotbar (When: Gathering) add more.";
        }
    }
}
