// Gathering presets for Home and Gather: one shared instance per hub, so both pages always show the same cards, the same
// selection and the same custom slots. Built-in presets and slots load as unsaved changes (never while the macro runs);
// saving a slot only writes that slot's file. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class PresetCardViewModel : ObservableObject {
        public const string EmptyText = "Empty preset slot — save your current gathering configuration.";
        public bool IsCustom { get; set; }
        public string Id { get; set; }          // "PineTree", "Overnight", "Quests", "custom1".."custom3"
        public int Slot { get; set; }
        public string Group { get; set; } = "";
        public string Glyph { get; set; } = "\uE734";
        public bool Recommended { get; set; }
        public string Usage { get; set; } = "";
        public string Requirements { get; set; } = "";
        public string Extra { get; set; } = "";

        string _name = "", _desc = "", _saved = "";
        PresetPreview _pv = new PresetPreview();
        bool _empty, _sel, _open, _edit;
        public string Name { get => _name; set { if (Set(ref _name, value)) OnPropertyChanged(nameof(Title)); } }
        public string Title => IsCustom && _empty ? $"Custom Preset {Slot}" : _name;
        public string Description { get => _desc; set { if (Set(ref _desc, value)) OnPropertyChanged(nameof(ShortText)); } }
        public string ShortText => IsCustom && _empty ? EmptyText : (_desc != "" ? _desc : "No description.");
        public string Saved { get => _saved; set { if (Set(ref _saved, value)) OnPropertyChanged(nameof(StateKey)); } }
        public PresetPreview Preview { get => _pv; set { _pv = value ?? new PresetPreview(); OnPropertyChanged(); OnPropertyChanged(nameof(Summary)); OnPropertyChanged(nameof(MoreText)); } }
        public string Summary => _empty ? "" : _pv.Summary;
        public string MoreText => _pv.MoreFields > 0 ? $"+ {_pv.MoreFields} more field(s)" : "";
        public bool IsEmpty { get => _empty; set { if (Set(ref _empty, value)) { OnPropertyChanged(nameof(IsFilled)); OnPropertyChanged(nameof(CanApply)); OnPropertyChanged(nameof(HasSlotTools)); OnPropertyChanged(nameof(ShowSaveEmpty)); OnPropertyChanged(nameof(Title)); OnPropertyChanged(nameof(ShortText)); OnPropertyChanged(nameof(Summary)); OnPropertyChanged(nameof(StateKey)); } } }
        public bool IsFilled => !_empty;
        public bool CanApply => !IsCustom || !_empty;           // built-in presets and saved slots
        public bool HasSlotTools => IsCustom && !_empty;        // edit, overwrite, clear
        public bool ShowSaveEmpty => IsCustom && _empty;        // the empty slot's one button
        /// <summary>Changes when a slot's content changes, so the card can fade from its old look to the new one.</summary>
        public string StateKey => _empty ? "empty" : "saved " + _saved;
        public bool IsSelected { get => _sel; set => Set(ref _sel, value); }
        public bool IsExpanded { get => _open; set => Set(ref _open, value); }
        public bool IsEditing { get => _edit; set => Set(ref _edit, value); }
        public string GroupHeader { get; set; }   // shown above the first card of a group, "" otherwise

        // ---- editor (custom slots)
        string _en = "", _ed = "", _ef = "", _ep = "", _es = "", _ew = "", _em = "", _eb = "", _er = "";
        public string EditName { get => _en; set => Set(ref _en, value); }
        public string EditDescription { get => _ed; set => Set(ref _ed, value); }
        public string EditField { get => _ef; set => Set(ref _ef, value); }
        public string EditPattern { get => _ep; set => Set(ref _ep, value); }
        public string EditSize { get => _es; set => Set(ref _es, value); }
        public string EditWidth { get => _ew; set => Set(ref _ew, value); }
        public string EditMinutes { get => _em; set => Set(ref _em, value); }
        public string EditBag { get => _eb; set => Set(ref _eb, value); }
        public string EditReturn { get => _er; set => Set(ref _er, value); }
    }

    public sealed class PresetsViewModel : ObservableObject {
        static readonly ConditionalWeakTable<PageContext, PresetsViewModel> Shared = new ConditionalWeakTable<PageContext, PresetsViewModel>();
        /// <summary>The one instance for this hub (Home and Gather both use it).</summary>
        public static PresetsViewModel For(PageContext ctx) => Shared.GetValue(ctx, c => new PresetsViewModel(c));

        readonly PageContext _ctx;
        readonly Profiles _profiles;
        public CustomPresets Customs { get; }
        /// <summary>Asks before overwriting or clearing a slot (a dialog; the self-test answers itself).</summary>
        public Func<string, bool> Confirm = text => MessageBox.Show(Application.Current?.MainWindow, text, "Waggle Hub", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        public PresetsViewModel(PageContext ctx, string customDir = null) {
            _ctx = ctx; _profiles = new Profiles(ctx.Store);
            Customs = new CustomPresets(ctx.Store, customDir);
            Motion.Get(ctx.Store);   // read the motion preference once, for the card animations
            string lastGroup = null;
            foreach (var p in Presets.BuiltIn) {
                BuiltIn.Add(new PresetCardViewModel { Id = p.Id, Group = p.Group, Glyph = p.Glyph, Recommended = p.Recommended, Name = p.Name, Description = p.Description,
                    Usage = p.Usage, Requirements = p.Requirements, Extra = p.Extra, GroupHeader = p.Group == lastGroup ? "" : p.Group,
                    Preview = Presets.Preview(Presets.Values(p.Id).ToDictionary(kv => kv.Key, kv => kv.Value)) });
                lastGroup = p.Group;
            }
            for (int n = 1; n <= CustomPresets.Count; n++) Custom.Add(new PresetCardViewModel { IsCustom = true, Id = "custom" + n, Slot = n, Group = "Your presets", Glyph = "\uE734" });
            ReloadCustom();

            SelectCommand = new RelayCommand(p => Select(Card(p)));
            ApplyCommand = new RelayCommand(p => Apply(Card(p)));
            DetailsCommand = new RelayCommand(p => { var c = Card(p); if (c != null) { c.IsExpanded = !c.IsExpanded; Select(c); } });
            SaveCurrentCommand = new RelayCommand(p => SaveCurrent(Card(p)));
            EditCommand = new RelayCommand(p => StartEdit(Card(p)));
            SaveEditCommand = new RelayCommand(p => SaveEdit(Card(p)));
            CancelEditCommand = new RelayCommand(p => { var c = Card(p); if (c != null) c.IsEditing = false; });
            ClearCommand = new RelayCommand(p => ClearSlot(Card(p)));
            ApplyPickedCommand = new RelayCommand(_ => Apply(Picked), _ => Picked != null && Picked.CanApply);
            // Home's compact picker: lists the built-in presets and the saved slots; it follows a slot being saved,
            // renamed or cleared, and a card chosen on Gather
            foreach (var c in Custom) c.PropertyChanged += (s, a) => {
                if (a.PropertyName != nameof(PresetCardViewModel.IsEmpty) && a.PropertyName != nameof(PresetCardViewModel.Name)) return;
                var keep = _picked;
                OnPropertyChanged(nameof(Choosable));
                if (keep != null && !keep.CanApply) keep = BuiltIn[0];
                _picked = null; Picked = keep;
            };
            _picked = BuiltIn[0];
        }

        /// <summary>The presets that can be applied: the built-in ones (recommended first), then the saved slots.</summary>
        public List<PresetCardViewModel> Choosable => All.Where(c => c.CanApply).ToList();
        PresetCardViewModel _picked;
        /// <summary>The preset chosen in Home's picker (Pine Tree — Recommended until another is chosen).</summary>
        public PresetCardViewModel Picked {
            get => _picked;
            set { if (value == null || ReferenceEquals(value, _picked)) { if (value != null) OnPropertyChanged(); return; } _picked = value; OnPropertyChanged(); foreach (var c in All) c.IsSelected = ReferenceEquals(c, value); }
        }
        public ICommand ApplyPickedCommand { get; }

        public List<PresetCardViewModel> BuiltIn { get; } = new List<PresetCardViewModel>();
        public List<PresetCardViewModel> Custom { get; } = new List<PresetCardViewModel>();
        public IEnumerable<PresetCardViewModel> All => BuiltIn.Concat(Custom);
        public PresetCardViewModel Card(object idOrCard) => idOrCard as PresetCardViewModel ?? All.FirstOrDefault(c => c.Id == idOrCard as string);

        public string FieldChoices => string.Join("|", FieldData.Fields);
        public string PatternChoices => string.Join("|", FieldData.Patterns);

        public ICommand SelectCommand { get; }
        public ICommand ApplyCommand { get; }
        public ICommand DetailsCommand { get; }
        public ICommand SaveCurrentCommand { get; }
        public ICommand EditCommand { get; }
        public ICommand SaveEditCommand { get; }
        public ICommand CancelEditCommand { get; }
        public ICommand ClearCommand { get; }

        /// <summary>Reads the three slot files again and updates the cards in place.</summary>
        public void ReloadCustom() {
            foreach (var c in Custom) {
                var s = Customs.Read(c.Slot);
                c.Name = s.IsEmpty ? "" : s.Name; c.Description = s.Description; c.Saved = s.Saved;
                c.Preview = Presets.Preview(s.Values);
                c.IsEmpty = s.IsEmpty;
                if (s.IsEmpty) { c.IsEditing = false; c.IsExpanded = false; }
            }
        }

        public void Select(PresetCardViewModel card) {
            if (card == null) return;
            foreach (var c in All) c.IsSelected = ReferenceEquals(c, card);
            if (card.CanApply && !ReferenceEquals(card, _picked)) { _picked = card; OnPropertyChanged(nameof(Picked)); }
        }

        public bool Apply(PresetCardViewModel card) {
            if (card == null) return false;
            if (card.IsCustom) {
                if (card.IsEmpty) { _ctx.Toast($"Custom Preset {card.Slot} is empty. Save your gathering settings into it first.", "info"); return false; }
                if (_ctx.Locked) { _ctx.Toast("Stop the macro first: settings are locked while it runs.", "warn"); return false; }
                var s = Customs.Read(card.Slot);
                if (s.IsEmpty) { ReloadCustom(); _ctx.Toast("That preset slot is empty now.", "warn"); return false; }
                int n = Customs.Apply(s);
                Select(card);
                _ctx.Toast(n > 0 ? $"Loaded '{s.Name}': {n} unsaved change(s). Save to keep them." : $"'{s.Name}' is already your setup.", "ok");
                return true;
            }
            if (!Setups.Use(_ctx, _profiles, "preset", card.Id)) return false;
            Select(card);
            return true;
        }

        public bool SaveCurrent(PresetCardViewModel card) {
            if (card == null || !card.IsCustom) return false;
            if (!card.IsEmpty && !Confirm($"Replace '{card.Name}' with your current gathering settings?\n\nIts name and description stay. Only this preset slot changes.")) return false;
            try {
                var name = card.IsEmpty ? $"Custom Preset {card.Slot}" : card.Name;
                Customs.Write(card.Slot, name, card.IsEmpty ? "" : card.Description);
            } catch (Exception ex) { _ctx.Toast("Could not save the preset: " + ex.Message, "warn"); return false; }
            ReloadCustom(); Select(card);
            _ctx.Toast($"Saved your gathering settings to '{card.Name}'.", "ok");
            return true;
        }

        public void StartEdit(PresetCardViewModel card) {
            if (card == null || !card.IsCustom || card.IsEmpty) return;
            var s = Customs.Read(card.Slot);
            string G(string key, string def = "") => s.Values.TryGetValue("Gather|" + key + "1", out var v) ? v : def;
            card.EditName = s.Name; card.EditDescription = s.Description;
            card.EditField = G("FieldName", "Pine Tree"); card.EditPattern = G("FieldPattern"); card.EditSize = G("FieldPatternSize", "M");
            card.EditWidth = G("FieldPatternReps", "3"); card.EditMinutes = G("FieldUntilMins", "10"); card.EditBag = G("FieldUntilPack", "95"); card.EditReturn = G("FieldReturnType", "Walk");
            foreach (var c in Custom) if (!ReferenceEquals(c, card)) c.IsEditing = false;
            card.IsEditing = true; Select(card);
        }

        public bool SaveEdit(PresetCardViewModel card) {
            if (card == null || !card.IsCustom || card.IsEmpty) return false;
            var name = (card.EditName ?? "").Trim();
            if (name == "") { _ctx.Toast("Give the preset a name.", "warn"); return false; }
            if (name.Length > 40) { _ctx.Toast("Keep the name under 40 characters.", "warn"); return false; }
            bool Num(string v, int lo, int hi) => int.TryParse(v, out var x) && x >= lo && x <= hi;
            if (!FieldData.Fields.Contains(card.EditField)) { _ctx.Toast("Pick a field.", "warn"); return false; }
            if (!Num(card.EditWidth, 1, 9) || !Num(card.EditMinutes, 1, 999) || !Num(card.EditBag, 0, 100)) { _ctx.Toast("Width is 1 to 9, time 1 to 999 minutes and the bag 0 to 100%.", "warn"); return false; }
            if (card.EditReturn != "Walk" && card.EditReturn != "Reset") { _ctx.Toast("Return by Walk or Reset.", "warn"); return false; }
            var s = Customs.Read(card.Slot);
            if (s.IsEmpty) { ReloadCustom(); _ctx.Toast("That preset slot is empty now.", "warn"); return false; }
            var v = new Dictionary<string, string>(s.Values);
            void Put(string key, string val) { if (!string.IsNullOrEmpty(val)) v["Gather|" + key + "1"] = val; }
            Put("FieldName", card.EditField); Put("FieldPattern", card.EditPattern); Put("FieldPatternSize", card.EditSize); Put("FieldPatternReps", card.EditWidth);
            Put("FieldUntilMins", card.EditMinutes); Put("FieldUntilPack", card.EditBag); Put("FieldReturnType", card.EditReturn);
            try { Customs.Write(card.Slot, name, card.EditDescription, v); } catch (Exception ex) { _ctx.Toast("Could not save the preset: " + ex.Message, "warn"); return false; }
            card.IsEditing = false;
            ReloadCustom();
            _ctx.Toast($"Saved '{name}'.", "ok");
            return true;
        }

        public bool ClearSlot(PresetCardViewModel card) {
            if (card == null || !card.IsCustom || card.IsEmpty) return false;
            if (!Confirm($"Clear '{card.Name}'?\n\nThe slot becomes empty and its file goes to the Recycle Bin. Your current settings don't change.")) return false;
            try { Customs.Clear(card.Slot); } catch (Exception ex) { _ctx.Toast("Could not clear the slot: " + ex.Message, "warn"); return false; }
            var old = card.Name;
            ReloadCustom();
            _ctx.Toast($"Cleared '{old}' (it is in the Recycle Bin).", "ok");
            return true;
        }
    }
}
