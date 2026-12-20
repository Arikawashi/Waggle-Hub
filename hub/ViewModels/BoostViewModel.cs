// Boost page. Rows whose key depends on a number (hotbar slot, chaser field) bind to Setting objects. Copyright (C) Arikawashi. GPL-3.0.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class ChipItem { public string Label { get; set; } public Setting Setting { get; set; } }
    public sealed class HotbarRow { public string Slot { get; set; } public Setting When { get; set; } public Setting Time { get; set; } public Setting Max { get; set; } }

    public sealed class BoostViewModel : ObservableObject, IRefreshPage {
        public const string HotbarWhen = "Never|Always|At Hive|Gathering|Attacking|Microconverter|Whirligig|Enzymes|GatherStart|Snowflake";
        public const string Slots = "None|2|3|4|5|6|7";
        static readonly string[] ChaserFields = { "BlueFlower", "Bamboo", "PineTree", "Dandelion", "Sunflower", "Clover", "Spider", "Pineapple", "Cactus", "Pumpkin", "Mushroom", "Strawberry", "Rose", "Pepper", "Stump", "Coconut" };
        readonly SettingsStore _store;

        public BoostViewModel(PageContext ctx) {
            _store = ctx.Store;
            ChaserChips = ChaserFields.Select(f => new ChipItem { Label = Regex.Replace(f, "([a-z])([A-Z])", "$1 $2"), Setting = _store.For("Boost", f + "BoosterCheck") }).ToList();
            Hotbar = Enumerable.Range(2, 6).Select(i => new HotbarRow { Slot = i.ToString(), When = _store.For("Boost", "HotbarWhile" + i), Time = _store.For("Boost", "HotbarTime" + i), Max = _store.For("Boost", "HotbarMax" + i) }).ToList();
            _store.For("Boost", "LastStickerStack").PropertyChanged += (s, e) => OnPropertyChanged(nameof(StickerLastUsed));
            // the "nothing boosts your field" hint follows every setting it depends on
            var keys = Enumerable.Range(1, 3).Select(i => _store.For("Boost", "FieldBooster" + i))
                .Concat(Enumerable.Range(2, 6).Select(i => _store.For("Boost", "HotbarWhile" + i)))
                .Concat(new[] { _store.For("Boost", "AutoFieldBoostActive"), _store.For("Gather", "FieldName1") });
            foreach (var k in keys) k.PropertyChanged += (s, e) => { OnPropertyChanged(nameof(NothingBoosts)); OnPropertyChanged(nameof(BoostHint)); OnPropertyChanged(nameof(UseBoosterText)); };
            UseBoosterCommand = new RelayCommand(() => {
                if (ctx.Locked) { ctx.Toast("Stop the macro first: settings are locked while it runs.", "warn"); return; }
                _store.Set("Boost", "FieldBooster1", BoostAdvice.BoosterFor(_store.Get("Gather", "FieldName1")));
                ctx.Toast("Booster 1 set. Save to keep it.", "ok");
            });
        }

        public bool NothingBoosts => BoostAdvice.NothingBoosts(_store);
        public string BoostHint => BoostAdvice.Text(_store);
        public string UseBoosterText => "Use the " + BoostAdvice.BoosterFor(_store.Get("Gather", "FieldName1")) + " Field Booster";
        public System.Windows.Input.ICommand UseBoosterCommand { get; }

        public List<ChipItem> ChaserChips { get; }
        public List<HotbarRow> Hotbar { get; }
        public string StickerLastUsed => "Last used: " + Format.Ago(_store.Get("Boost", "LastStickerStack"));
        public void Refresh() => OnPropertyChanged(nameof(StickerLastUsed));
    }
}
