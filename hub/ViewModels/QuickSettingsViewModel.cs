// Home's quick settings: the same settings as on Gather and Movement (same keys, same unsaved changes), plus the
// preset cards, the profile loader and the auto-stop time. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class QuickSettingsViewModel : ObservableObject {
        readonly PageContext _ctx;
        readonly Profiles _profiles;

        public QuickSettingsViewModel(PageContext ctx, Action<string> navigate) {
            _ctx = ctx; _profiles = new Profiles(ctx.Store);
            PresetCards = PresetsViewModel.For(ctx);
            Fields = Enumerable.Range(1, 3).Select(n => new FieldPanel(ctx.Store, n)).ToList();
            LoadCommand = new RelayCommand(() => { if (Selected != null) Setups.Use(_ctx, _profiles, Selected.Kind, Selected.Name); });
            GoCommand = new RelayCommand(p => navigate((string)p));
            Setups.ProfilesChanged += FillSetups;
            ctx.Store.For("Launcher", "StopAfterHours", "Launcher").PropertyChanged += (s, e) => OnPropertyChanged(nameof(StopAfter));
            FillSetups();
        }

        // ---- preset cards (the same instance as on Gather) and the profile loader
        public PresetsViewModel PresetCards { get; }
        public bool HasProfiles => SetupItems != null && SetupItems.Count > 0;
        public List<SetupItem> SetupItems { get; private set; }
        SetupItem _sel;
        public SetupItem Selected { get => _sel; set { if (Set(ref _sel, value)) OnPropertyChanged(nameof(SetupHelp)); } }
        public string SetupHelp => HasProfiles ? Setups.Help(_profiles, _sel) : "No profiles yet. Save one on the Gather page.";
        public ICommand LoadCommand { get; }

        void FillSetups() {
            var keep = _sel == null ? null : _sel.Kind + "|" + _sel.Name;
            SetupItems = Setups.Items(_profiles, presets: false);
            OnPropertyChanged(nameof(SetupItems)); OnPropertyChanged(nameof(HasProfiles));
            Selected = SetupItems.FirstOrDefault(i => i.Kind + "|" + i.Name == keep) ?? SetupItems.FirstOrDefault();
            OnPropertyChanged(nameof(SetupHelp));
        }

        // ---- which field the rows below edit (not a setting)
        string _slot = "1";
        public string Slot { get => _slot; set { if (Set(ref _slot, value ?? "1")) OnPropertyChanged(nameof(Current)); } }
        public FieldPanel Current => Fields[int.Parse(_slot) - 1];
        public List<FieldPanel> Fields { get; }
        public string PatternChoices => string.Join("|", FieldData.Patterns);

        // ---- auto-stop: a Waggle Hub preference in launcher.ini, saved at once (works while the macro runs)
        public const string StopChoices = "Never=0|After 1 hour(s)=1|After 2 hour(s)=2|After 3 hour(s)=3|After 4 hour(s)=4|After 6 hour(s)=6|After 8 hour(s)=8|After 12 hour(s)=12|After 24 hour(s)=24";
        public string StopAfter {
            get { var v = _ctx.Store.Get("Launcher", "StopAfterHours", "Launcher"); return string.IsNullOrEmpty(v) ? "0" : v; }
            set { if (value != null && value != StopAfter) { _ctx.Store.WriteNow("Launcher", "StopAfterHours", value, "Launcher", out _); AutoStopChanged?.Invoke(); OnPropertyChanged(); } }
        }
        public event Action AutoStopChanged;

        public ICommand GoCommand { get; }
    }
}
