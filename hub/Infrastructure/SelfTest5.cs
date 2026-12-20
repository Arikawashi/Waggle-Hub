// Self-test for the gathering presets: the built-in cards, the three custom slots (in a temporary folder; the real
// engine\settings\presets folder is only listed), Home and Gather sharing one set of cards, and the motion setting.
// Works on the COPY of the settings. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using WaggleHub.Controls;
using WaggleHub.Services;
using WaggleHub.ViewModels;
using WaggleHub.Views;

namespace WaggleHub {
    public static partial class SelfTest {
        static void Step5(SettingsStore store, string tmp, Action<string, string> toast, Func<bool> isLocked, Action<bool> setLocked, string outDir) {
            var ctx = new PageContext { Store = store, Toast = toast, State = () => new MacroState { State = isLocked() ? "Running" : "Stopped", Locked = isLocked(), Open = true },
                Send = c => true, RobloxOpen = () => false };
            var realPresets = Path.Combine(Paths.Engine, @"settings\presets");
            var realBefore = Listing(realPresets);
            var hive = store.Get("Settings", "HiveSlot");
            var dir = Path.Combine(tmp, "presets");
            store.Discard();

            // ---- built-in presets
            var first = Presets.BuiltIn[0];
            Check("Presets: Pine Tree — Recommended is first and the only recommended one", first.Id == "PineTree" && first.Name == "Pine Tree — Recommended" && first.Recommended
                && Presets.BuiltIn.Count(p => p.Recommended) == 1);
            Check("Presets: the recommended one is called a starting setup, not proven best", first.Description.Contains("suggested starting setup") && !first.Description.ToLower().Contains("best"));
            var pine = FieldData.Defaults["Pine Tree"];
            var pv = Presets.Preview(Presets.Values("PineTree").ToDictionary(k => k.Key, k => k.Value));
            Check("Presets: Pine Tree preview shows the engine's own values", pv.Field == "Pine Tree" && pv.Pattern == pine["pattern"] && pv.Size == pine["size"] && pv.Width == pine["width"]
                && pv.Minutes == pine["gathertime"] && pv.BagPercent == pine["percent"] && pv.Return == "Walk", pv.Summary);
            Check("Presets: every built-in preset walks home and has a description, usage and needs",
                Presets.BuiltIn.All(p => Presets.Values(p.Id).Any(kv => kv.Key == "Gather|FieldReturnType1" && kv.Value == "Walk") && p.Description != "" && p.Usage != "" && p.Requirements != ""));
            Check("Presets: names are all different", Presets.BuiltIn.Select(p => p.Name).Distinct().Count() == Presets.BuiltIn.Count);

            // ---- Home and Gather share one set of cards
            var gv = new GatherViewModel(ctx); var qs = new QuickSettingsViewModel(ctx, n => { });
            Check("Presets: Home and Gather use the same cards", ReferenceEquals(gv.PresetCards, qs.PresetCards) && ReferenceEquals(gv.PresetCards, PresetsViewModel.For(ctx)));
            var shared = gv.PresetCards;
            var gview = new GatherView { DataContext = gv }; var gw = Host(gview);
            var hview = new PresetsPanel { DataContext = qs.PresetCards, Compact = true }; var hw = Host(hview, 700);
            Check("Presets: both pages draw 3 built-in cards and 3 slots", FindAll<PresetCard>(gview).Count() == 6 && FindAll<PresetCard>(hview).Count() == 6);
            shared.Select(shared.Card("Overnight")); gw.UpdateLayout(); hw.UpdateLayout();
            Check("Presets: selecting on one page selects on the other", FindAll<PresetCard>(gview).Count(c => c.IsSelected) == 1 && FindAll<PresetCard>(hview).Count(c => c.IsSelected) == 1
                && ((PresetCardViewModel)FindAll<PresetCard>(hview).First(c => c.IsSelected).DataContext).Id == "Overnight");
            Check("Home picker: lists the built-in presets, Pine Tree — Recommended first; empty slots left out",
                shared.Choosable.First().Id == "PineTree" && shared.Choosable.Count == shared.BuiltIn.Count + shared.Custom.Count(c => !c.IsEmpty));
            Check("Home picker: follows the card chosen on Gather", shared.Picked?.Id == "Overnight");
            shared.Picked = shared.Card("PineTree");
            Check("Home picker: picking selects the card on Gather", shared.Card("PineTree").IsSelected && !shared.Card("Overnight").IsSelected);

            // applying a built-in preset: unsaved changes, never the hive slot, never while running
            Check("Presets: apply loads Pine Tree as unsaved changes", shared.Apply(shared.Card("PineTree")) && store.Get("Gather", "FieldName1") == "Pine Tree"
                && store.Get("Gather", "FieldReturnType1") == "Walk" && shared.Card("PineTree").IsSelected);
            Check("Presets: applying never touches the hive slot", store.Get("Settings", "HiveSlot") == hive && !store.IsPending("Settings", "HiveSlot"));
            store.Discard();
            setLocked(true); bool ran = shared.Apply(shared.Card("Quests")); setLocked(false);
            Check("Presets: refused while the macro runs", !ran && store.PendingCount == 0);

            // ---- the three custom slots, in a temporary folder
            var pvm = new PresetsViewModel(ctx, dir); pvm.Customs.UseRecycleBin = false;
            bool answer = true; pvm.Confirm = q => answer;
            Check("Slots: three, all empty at first", pvm.Custom.Count == 3 && pvm.Custom.All(c => c.IsEmpty && c.Title == "Custom Preset " + c.Slot && c.ShortText == PresetCardViewModel.EmptyText));
            var s1 = pvm.Custom[0];
            store.Set("Gather", "FieldName1", "Rose"); store.Set("Gather", "FieldUntilMins1", "17");
            Check("Slots: save current settings into an empty slot", pvm.SaveCurrent(s1) && !s1.IsEmpty && s1.Name == "Custom Preset 1" && File.Exists(Path.Combine(dir, "custom1.ini")));
            pvm.Picked = s1;
            Check("Home picker: a saved slot appears and can be picked", pvm.Choosable.Contains(s1) && pvm.Picked == s1);
            var raw = File.ReadAllText(Path.Combine(dir, "custom1.ini"));
            Check("Slots: a slot holds only Gather settings", !raw.Contains("[Settings]") && !raw.Contains("HiveSlot") && !raw.ToLower().Contains("webhook") && raw.Contains("[Gather]") && raw.Contains("FieldUntilMins1=17"));
            store.Discard();

            pvm.StartEdit(s1);
            Check("Slots: the editor opens with the slot's values", s1.IsEditing && s1.EditField == "Rose" && s1.EditMinutes == "17");
            s1.EditName = "Rose quick"; s1.EditDescription = "Short Rose runs\nfor testing"; s1.EditMinutes = "8"; s1.EditBag = "90";
            Check("Slots: saving an edit", pvm.SaveEdit(s1) && !s1.IsEditing && s1.Name == "Rose quick" && s1.Preview.Minutes == "8");
            Check("Slots: editing a slot never changes the current settings", store.PendingCount == 0);
            s1.EditName = ""; pvm.StartEdit(s1); s1.EditName = "  ";
            Check("Slots: a slot needs a name", !pvm.SaveEdit(s1));
            pvm.Custom[0].IsEditing = false;

            var again = new PresetsViewModel(ctx, dir);   // as after a restart
            Check("Slots: name and description persist after a restart", again.Custom[0].Name == "Rose quick" && again.Custom[0].Description == "Short Rose runs for testing"
                && again.Custom[0].Preview.Minutes == "8" && again.Custom[1].IsEmpty && again.Custom[2].IsEmpty);

            var savedAt = File.ReadAllText(Path.Combine(dir, "custom1.ini"));
            answer = false; store.Set("Gather", "FieldUntilMins1", "33");
            Check("Slots: overwrite asks first (No keeps the slot)", !pvm.SaveCurrent(s1) && File.ReadAllText(Path.Combine(dir, "custom1.ini")) == savedAt);
            answer = true;
            Check("Slots: overwrite with Yes keeps the name and description", pvm.SaveCurrent(s1) && s1.Name == "Rose quick" && s1.Description == "Short Rose runs for testing" && s1.Preview.Minutes == "33");
            store.Discard();

            Check("Slots: apply fills the unsaved changes", pvm.Apply(s1) && store.Get("Gather", "FieldUntilMins1") == "33" && store.IsPending("Gather", "FieldUntilMins1"));
            Check("Slots: applying a slot never touches the hive slot", !store.IsPending("Settings", "HiveSlot"));
            store.Discard();
            setLocked(true); ran = pvm.Apply(s1); setLocked(false);
            Check("Slots: refused while the macro runs", !ran && store.PendingCount == 0);
            Check("Slots: an empty slot cannot be applied", !pvm.Apply(pvm.Custom[1]) && store.PendingCount == 0);

            store.Set("Gather", "FieldName1", "Pepper"); pvm.SaveCurrent(pvm.Custom[2]); store.Discard();
            // a picture of the cards: details open, a saved slot, the editor open
            var motion0 = Motion.Get(store); Motion.Set(store, "Off");   // the finished look, not a frame of an animation
            var panel = new PresetsPanel { DataContext = pvm }; var pw = Host(panel, 900);
            pvm.Card("PineTree").IsExpanded = true; pvm.StartEdit(pvm.Custom[2]); pw.UpdateLayout();
            Save(panel, Path.Combine(outDir, "presets.png"));
            Motion.Set(store, motion0);
            Check("Presets: the details show the field and pattern", FindAll<System.Windows.Controls.TextBlock>(panel).Any(t => t.Text == "CornerXSnake" && t.IsVisible));
            pvm.Custom[2].IsEditing = false; pw.Close();
            Check("Slots: slots are independent", pvm.Custom[2].Preview.Field == "Pepper" && pvm.Custom[0].Name == "Rose quick" && pvm.Custom[1].IsEmpty);
            answer = false;
            Check("Slots: clear asks first (No keeps it)", !pvm.ClearSlot(s1) && !s1.IsEmpty);
            answer = true;
            pvm.Picked = s1;   // the picker shows this slot when it is cleared
            Check("Slots: clear with Yes empties the slot", pvm.ClearSlot(s1) && s1.IsEmpty && s1.Title == "Custom Preset 1" && !File.Exists(Path.Combine(dir, "custom1.ini")) && !pvm.Custom[2].IsEmpty);
            Check("Home picker: a cleared slot leaves the list; the picker goes back to Pine Tree", !pvm.Choosable.Contains(s1) && pvm.Picked?.Id == "PineTree");
            Check("Slots: the real presets folder is untouched", Listing(realPresets) == realBefore);

            // ---- motion: Off shows and hides at once
            var old = Motion.Get(store);
            Motion.Set(store, "Off");
            var box = new System.Windows.Controls.Border { Height = 20 }; var bw = Host(box, 300);
            Anim.SetShow(box, false);  Anim.SetShow(box, true);
            Check("Motion Off: a panel shows at once", box.Visibility == Visibility.Visible && box.Opacity == 1);
            Anim.SetShow(box, false);
            Check("Motion Off: and hides at once", box.Visibility == Visibility.Collapsed);
            Motion.Set(store, old);

            // ---- the theme's own animations follow Motion (Services\ThemeMotion.cs)
            string themeText = null;
            using (var s = typeof(ThemeMotion).Assembly.GetManifestResourceStream("WaggleHub.Themes.Theme.xaml"))
                if (s != null) using (var r = new StreamReader(s)) themeText = r.ReadToEnd();
            Check("Motion: the theme's text is in the program", themeText != null && themeText.Contains("C.Gold"));
            if (themeText != null) {
                var durs = System.Text.RegularExpressions.Regex.Matches(themeText, @"Duration=""0:0:0\.\d+""").Count;
                var off = ThemeMotion.Adjust(themeText, "Off"); var red = ThemeMotion.Adjust(themeText, "Reduced");
                Check("Motion Off: every theme animation is instant", durs > 20 && !System.Text.RegularExpressions.Regex.IsMatch(off, @"Duration=""0:0:0\.\d+"""), durs + " animations");
                Check("Motion Reduced: fades stay, movement / scale / rotation are instant",
                    !System.Text.RegularExpressions.Regex.IsMatch(red, @"TargetProperty=""(X|Y|ScaleX|ScaleY|Angle)""[^>]*Duration=""0:0:0\.\d+""")
                    && System.Text.RegularExpressions.Regex.IsMatch(red, @"TargetProperty=""Opacity""[^>]*Duration=""0:0:0\.1"""));
                Check("Motion Full: the theme is unchanged", ThemeMotion.Adjust(themeText, "Full") == themeText);
                bool parses; try { parses = System.Windows.Markup.XamlReader.Parse(off) is ResourceDictionary && System.Windows.Markup.XamlReader.Parse(red) is ResourceDictionary; } catch { parses = false; }
                Check("Motion: the adjusted themes load", parses);
            }
            bw.Close(); gw.Close(); hw.Close();
            store.Discard();
        }
    }
}
