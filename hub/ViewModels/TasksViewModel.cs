// Tasks page with its Planters tab. The task groups are data:
// each group lists its tasks, and each task its small options. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    // ---- small options under a task (one DataTemplate each)
    public abstract class TaskOpt { public string Label { get; set; } public Setting Setting { get; set; } }
    public sealed class SegOpt : TaskOpt { public string Choices { get; set; } }
    public sealed class ChipOpt : TaskOpt { }
    public sealed class DropOpt : TaskOpt { public string Choices { get; set; } public double Width { get; set; } = 130; }
    public sealed class NumOpt : TaskOpt { public double Min { get; set; } public double Max { get; set; } public double Step { get; set; } = 1; public double Width { get; set; } = 54; }

    public sealed class TaskItem : ObservableObject {
        readonly SettingsStore _store; readonly string _lastKey;
        public TaskItem(SettingsStore store, string label, string checkKey, string lastKey, params TaskOpt[] options) {
            _store = store; Label = label; _lastKey = lastKey; Key = checkKey;
            On = store.For("Collect", checkKey);
            Options = options.ToList();
            if (lastKey != null) store.For("Collect", lastKey).PropertyChanged += (s, e) => Refresh();
        }
        public string Label { get; }
        public string Key { get; }
        public Setting On { get; }
        public List<TaskOpt> Options { get; }
        public bool HasOptions => Options.Count > 0;
        public bool HasLast => _lastKey != null;
        public string LastText => _lastKey == null ? "" : "Last run " + Format.Ago(_store.Get("Collect", _lastKey));
        public void Refresh() => OnPropertyChanged(nameof(LastText));
    }

    public sealed class BossRow : ObservableObject {
        public string Name { get; set; } public string Key { get; set; } public long Secs { get; set; }
        public string Respawn { get; set; } public Badge Next { get; } = new Badge(); public string Last { get; set; }
        public void Changed() { OnPropertyChanged(nameof(Respawn)); OnPropertyChanged(nameof(Last)); }
    }

    public sealed class SlotRow { public string Choices { get; set; } public string Slot { get; set; } public Setting Item { get; set; } public Setting Amount { get; set; } public Setting Repeat { get; set; } }

    public sealed class TaskGroup : ObservableObject {
        readonly SettingsStore _store;
        public TaskGroup(SettingsStore store) { _store = store; }
        public string Title { get; set; }
        public string Glyph { get; set; }
        public string Summary { get; set; }
        public bool Open { get; set; }
        public string Banner { get; set; }
        public string InterruptLabel { get; set; }
        public Setting Interrupt { get; set; }
        public bool HasInterrupt => Interrupt != null;
        public bool HasBanner => Banner != null;
        public bool HasRespawn { get; set; }
        public List<BossRow> Bosses { get; set; }
        public bool HasBosses => Bosses != null;
        public List<TaskItem> Items { get; set; } = new List<TaskItem>();
        public List<ChipItem> IgnoreChips { get; set; }
        public bool HasIgnore => IgnoreChips != null;
        public bool IsBlender { get; set; }
        /// <summary>A section heading shown above the first group of a section ("Collect", "Fight").</summary>
        public string Heading { get; set; }
        public bool HasHeading => Heading != null;

        /// <summary>Blender and Shrine: the slots that have an item (3 blender, 2 shrine).</summary>
        int SlotsSet() => Enumerable.Range(1, 3).Count(i => Picked(_store.Get("Blender", "BlenderItem" + i))) + Enumerable.Range(1, 2).Count(i => Picked(_store.Get("Shrine", "ShrineItem" + i)));
        static bool Picked(string v) => !string.IsNullOrEmpty(v) && v != "None";

        /// <summary>"3 of 8 on" from its own task switches (not the "interrupt gathering" options); Blender and Shrine: "2 of 5 set".</summary>
        public string Count { get {
            if (IsBlender) return $"{SlotsSet()} of 5 set";
            int on = Items.Count(i => _store.Get("Collect", i.Key) == "1"); return Items.Count > 0 ? $"{on} of {Items.Count} on" : ""; } }
        public bool AnyOn => IsBlender ? SlotsSet() > 0 : Items.Any(i => _store.Get("Collect", i.Key) == "1");
        public void Recount() { OnPropertyChanged(nameof(Count)); OnPropertyChanged(nameof(AnyOn)); }
    }

    public sealed class PlanterSlot {
        public string Slot { get; set; } public bool Empty { get; set; } public string Name { get; set; } public string Sub { get; set; }
        public double Percent { get; set; } public string LeftText { get; set; } public bool Ready { get; set; } public string EstText { get; set; } public bool HasEst { get; set; }
    }
    public sealed class PlannerRow { public string Nectar { get; set; } public string Level { get; set; } public string Planted { get; set; } public string Minimum { get; set; } public string Decision { get; set; } public string When { get; set; } public bool Below { get; set; } }
    public sealed class NectarRow { public int Index { get; set; } public string Number { get; set; } public Setting Priority { get; set; } public Setting Min { get; set; } public bool Custom { get; set; } public bool CanUp { get; set; } public bool CanDown { get; set; } }
    public sealed class CycleRow { public string Cycle { get; set; } public Setting Planter { get; set; } public Setting Field { get; set; } public Setting Glitter { get; set; } public Setting AutoFull { get; set; } }
    public sealed class ManualSlot : ObservableObject {
        public string Title { get; set; } public bool Open { get; set; } public List<CycleRow> Cycles { get; set; } public List<ChipItem> Chips { get; set; }
        public string Summary => Cycles.Count(c => !string.IsNullOrEmpty(c.Planter.Value)) + " cycle(s) set";
        public void Recount() => OnPropertyChanged(nameof(Summary));
    }

    public sealed class TasksViewModel : ObservableObject, IRefreshPage {
        public const string FieldNames = "Sunflower|Dandelion|Mushroom|Blue Flower|Clover|Spider|Strawberry|Bamboo|Pineapple|Stump|Cactus|Pumpkin|Pine Tree|Rose|Mountain Top|Coconut|Pepper";
        public const string Nectars = "None|Comforting|Refreshing|Satisfying|Motivating|Invigorating";
        public const string ManualPlanters = "|Plastic|Candy|Blue Clay|Red Clay|Tacky|Pesticide|Heat Treated|Hydroponic|Petal|Planter of Plenty|Paper|Ticket";
        public const string BlendItems = "None|RedExtract|BlueExtract|Enzymes|Oil|Glue|TropicalDrink|Gumdrops|MoonCharms|Glitter|StarJelly|PurplePotion|SoftWax|HardWax|SwirledWax|CausticWax|FieldDice|SmoothDice|LoadedDice|SuperSmoothie|Turpentine";
        public const string ShrineItems = "None|RedExtract|BlueExtract|BlueBerry|Pineapple|StrawBerry|Sunflower|Enzymes|Oil|Glue|TropicalDrink|Gumdrops|MoonCharms|Glitter|StarJelly|PurplePotion|CloudVial|AntPass|SoftWax|HardWax|SwirledWax|CausticWax|FieldDice|SmoothDice|LoadedDice|Turpentine";
        public static readonly string Repeat = "Forever=Infinite|" + string.Join("|", Enumerable.Range(1, 30).Select(i => $"{i} times={i}"));
        public const string ManualFields = "|" + FieldNames;
        public const string Harvest = "30 mins|1 hour|2 hours|3 hours|4 hours|5 hours|6 hours";
        const string Kill = "5 min=5|10 min=10|15 min=15|Until killed=Kill";
        const string Amulet = "Keep old=1|Do nothing=0";

        readonly SettingsStore _s;

        public TasksViewModel(PageContext ctx, bool planters = false) {
            _s = ctx.Store;
            Tab = planters ? "Planters" : "Tasks";
            Groups = BuildGroups();
            foreach (var g in Groups) foreach (var i in g.Items) i.On.PropertyChanged += (s, e) => g.Recount();
            var blend = Groups.First(g => g.IsBlender);
            for (int i = 1; i <= 3; i++) _s.For("Blender", "BlenderItem" + i).PropertyChanged += (s, e) => blend.Recount();
            for (int i = 1; i <= 2; i++) _s.For("Shrine", "ShrineItem" + i).PropertyChanged += (s, e) => blend.Recount();
            foreach (var k in new[] { "ShrineCheck", "LastShrine" }) _s.For("Shrine", k).PropertyChanged += (s, e) => { OnPropertyChanged(nameof(ShrineBadge)); OnPropertyChanged(nameof(ShrineHelp)); };
            _s.For("Collect", "MonsterRespawnTime").PropertyChanged += (s, e) => UpdateBosses();
            UpdateBosses();

            // ---- planters
            _s.For("Planters", "PlanterMode").PropertyChanged += (s, e) => { OnPropertyChanged(nameof(AutoMode)); OnPropertyChanged(nameof(ManualMode)); };
            _s.For("Planters", "nPreset").PropertyChanged += (s, e) => DrawNectars();
            for (int i = 1; i <= 5; i++) foreach (var k in new[] { "priority", "minPercent" }) _s.For("Planters", $"n{i}{k}");
            foreach (var i in Enumerable.Range(1, 3)) foreach (var k in new[] { "PlanterName", "PlanterField", "PlanterHarvestTime", "PlanterNectar", "PlanterEstPercent" })
                _s.For("Planters", k + i).PropertyChanged += (s, e) => UpdatePlanterTimers();
            MoveNectarCommand = new RelayCommand(p => { var a = ((string)p).Split(','); MoveNectar(int.Parse(a[0]), int.Parse(a[1])); });
            DrawNectars();
            UpdatePlanterTimers();
            UpdatePlanner();
            PlanterChips = Chips("Planters", new[] { "Plastic=PlasticPlanterCheck", "Candy=CandyPlanterCheck", "Blue Clay=BlueClayPlanterCheck", "Red Clay=RedClayPlanterCheck", "Tacky=TackyPlanterCheck",
                "Pesticide=PesticidePlanterCheck", "Heat-Treated=HeatTreatedPlanterCheck", "Hydroponic=HydroponicPlanterCheck", "Petal=PetalPlanterCheck", "Paper=PaperPlanterCheck", "Ticket=TicketPlanterCheck", "Planter of Plenty=PlanterOfPlentyCheck" });
            FieldChips = new[] { "Bamboo", "BlueFlower", "Cactus", "Clover", "Coconut", "Dandelion", "MountainTop", "Mushroom", "Pepper", "PineTree", "Pineapple", "Pumpkin", "Rose", "Spider", "Strawberry", "Stump", "Sunflower" }
                .Select(f => new ChipItem { Label = Spaced(f), Setting = _s.For("Planters", f + "FieldCheck") }).ToList();
            ManualSlots = Enumerable.Range(1, 3).Select(n => {
                var sec = "Slot " + n;
                var slot = new ManualSlot { Title = "Slot " + n, Open = n == 1,
                    Cycles = Enumerable.Range(1, 9).Select(c => { var pre = $"MSlot{n}Cycle{c}"; return new CycleRow { Cycle = c.ToString(),
                        Planter = _s.For(sec, pre + "Planter", "Manual"), Field = _s.For(sec, pre + "Field", "Manual"), Glitter = _s.For(sec, pre + "Glitter", "Manual"), AutoFull = _s.For(sec, pre + "AutoFull", "Manual") }; }).ToList(),
                    Chips = Chips("Planters", new[] { $"Gather in field=MPlanterGather{n}", $"Hold (do not harvest)=MPlanterHold{n}", $"Smoking=MPlanterSmoking{n}", $"Puff mode=MPuffMode{n}" }) };
                foreach (var c in slot.Cycles) c.Planter.PropertyChanged += (s, e) => slot.Recount();
                return slot;
            }).ToList();
            ManualChips = Chips("Planters", new[] { "Gather in all planter fields=MPlanterGatherA", "Puff mode for all=MPuffModeA", "Convert full bag after harvest=MConvertFullBagHarvest", "Collect planter loot=MGatherPlanterLoot" });
        }

        static string Spaced(string s) => Regex.Replace(s, "([a-z])([A-Z])", "$1 $2");
        List<ChipItem> Chips(string sec, string[] pairs) => pairs.Select(p => { var a = p.Split('='); return new ChipItem { Label = a[0], Setting = _s.For(sec, a[1]) }; }).ToList();
        TaskItem T(string label, string key, string last, params TaskOpt[] o) => new TaskItem(_s, label, key, last, o);
        Setting C(string key) => _s.For("Collect", key);

        // ---------------------------------------------------------------- tabs
        string _tab;
        public string Tab { get => _tab; set { if (Set(ref _tab, value)) { OnPropertyChanged(nameof(ShowTasks)); OnPropertyChanged(nameof(ShowPlanters)); } } }
        public bool ShowTasks => _tab != "Planters";
        public bool ShowPlanters => _tab == "Planters";

        // ---------------------------------------------------------------- collect and fight
        public List<TaskGroup> Groups { get; }

        List<TaskGroup> BuildGroups() {
            var g = new List<TaskGroup>();
            g.Add(new TaskGroup(_s) { Title = "Dispensers", Glyph = "\uE7B8", Summary = "Wealth Clock and free item dispensers", Open = true, Items = new List<TaskItem> {
                T("Wealth Clock", "ClockCheck", "LastClock"), T("Honey Dispenser", "HoneyDisCheck", "LastHoneyDis"), T("Treat Dispenser", "TreatDisCheck", "LastTreatDis"),
                T("Blueberry Dispenser", "BlueberryDisCheck", "LastBlueberryDis"), T("Strawberry Dispenser", "StrawberryDisCheck", "LastStrawberryDis"),
                T("Coconut Dispenser", "CoconutDisCheck", "LastCoconutDis"), T("Royal Jelly Dispenser", "RoyalJellyDisCheck", "LastRoyalJellyDis"), T("Glue Dispenser", "GlueDisCheck", "LastGlueDis") } });
            g.Add(new TaskGroup(_s) { Title = "Passes and machines", Glyph = "\uE7BF", Summary = "Ant Pass, Robo Pass, Honeystorm, Sticker Printer", Items = new List<TaskItem> {
                T("Ant Pass", "AntPassCheck", "LastAntPass", new SegOpt { Label = "Then", Choices = "Pass|Challenge", Setting = C("AntPassAction") }, new ChipOpt { Label = "Use tickets", Setting = C("AntPassBuyCheck") }),
                T("Robo Pass", "RoboPassCheck", "LastRoboPass"), T("Honeystorm", "HoneystormCheck", "LastHoneystorm"),
                T("Sticker Printer", "StickerPrinterCheck", "LastStickerPrinter", new DropOpt { Label = "Egg", Choices = "Basic|Silver|Gold|Diamond|Mythic", Setting = C("StickerPrinterEgg") }) } });
            g.Add(new TaskGroup(_s) { Title = "Beesmas", Glyph = "\uE9CA", Summary = "Only used while the Beesmas event is on",
                Banner = "These run only during Beesmas. The macro checks whether the event is active by itself.",
                InterruptLabel = "Allow Beesmas tasks to interrupt gathering", Interrupt = C("BeesmasGatherInterruptCheck"), Items = new List<TaskItem> {
                T("Stockings", "StockingsCheck", "LastStockings"), T("Wreath", "WreathCheck", "LastWreath"), T("Feast", "FeastCheck", "LastFeast"), T("Robo Party de-level", "RBPDelevelCheck", "LastRBPDelevel"),
                T("Gingerbread House", "GingerbreadCheck", "LastGingerbread"), T("Snow Machine", "SnowMachineCheck", "LastSnowMachine"), T("Candles", "CandlesCheck", "LastCandles"),
                T("Samovar", "SamovarCheck", "LastSamovar"), T("Lid Art", "LidArtCheck", "LastLidArt"), T("Gummy Beacon", "GummyBeaconCheck", "LastGummyBeacon") } });
            g.Add(new TaskGroup(_s) { Title = "Memory Match", Glyph = "\uE8F1", Summary = "Games and items to skip",
                InterruptLabel = "Allow Memory Match to interrupt gathering", Interrupt = C("MemoryMatchInterruptCheck"),
                Items = new[] { "Normal", "Mega", "Night", "Extreme", "Winter" }.Select(d => T(d + " Memory Match", d + "MemoryMatchCheck", "Last" + d + "MemoryMatch")).ToList(),
                IgnoreChips = new[] { "MicroConverter", "SunflowerSeed", "JellyBean", "RoyalJelly", "Ticket", "CyanTrim", "Oil", "Strawberry", "Coconut", "TropicalDrink", "RedExtract", "MagicBean", "Pineapple", "StarJelly", "Enzyme",
                    "BlueExtract", "Gumdrop", "FieldDice", "MoonCharm", "Blueberry", "Glitter", "Stinger", "Treat", "Glue", "CloudVial", "SoftWax", "HardWax", "SwirledWax", "NightBell", "Honeysuckle",
                    "SuperSmoothie", "SmoothDice", "Neonberry", "Gingerbread", "SilverEgg", "GoldEgg", "DiamondEgg" }.Select(i => new ChipItem { Label = Spaced(i), Setting = C(i + "MatchIgnore") }).ToList() });
            g.Add(new TaskGroup(_s) { Title = "Bug runs", Glyph = "\uEBE8", Summary = "Kill field mobs and pick up their loot",
                InterruptLabel = "Allow bug runs to interrupt gathering", Interrupt = C("BugrunInterruptCheck"), HasRespawn = true,
                Items = new[] { "Ladybugs=Ladybugs", "Rhino Beetles=RhinoBeetles", "Spider=Spider", "Mantis=Mantis", "Scorpions=Scorpions", "Werewolf=Werewolf" }.Select(p => { var a = p.Split('=');
                    return T(a[0], $"Bugrun{a[1]}Check", $"LastBugrun{a[1]}", new ChipOpt { Label = "Collect loot", Setting = C($"Bugrun{a[1]}Loot") }); }).ToList() });
            g.Add(new TaskGroup(_s) { Title = "Bosses", Glyph = "\uE7C1", Summary = "King Beetle, Tunnel Bear, Stump Snail, Commando Chick, Coconut Crab",
                Bosses = new List<BossRow> {
                    new BossRow { Name = "King Beetle", Key = "LastKingBeetle", Secs = 86400 }, new BossRow { Name = "Tunnel Bear", Key = "LastTunnelBear", Secs = 172800 },
                    new BossRow { Name = "Stump Snail", Key = "LastStumpSnail", Secs = 345600 }, new BossRow { Name = "Commando Chick", Key = "LastCommando", Secs = 1800 },
                    new BossRow { Name = "Coconut Crab", Key = "LastCocoCrab", Secs = 129600 } },
                Items = new List<TaskItem> {
                    T("King Beetle", "KingBeetleCheck", "LastKingBeetle", new ChipOpt { Label = "Baby Love", Setting = C("KingBeetleBabyCheck") }, new SegOpt { Label = "Amulet", Choices = Amulet, Setting = C("KingBeetleAmuletMode") }),
                    T("Tunnel Bear", "TunnelBearCheck", "LastTunnelBear", new ChipOpt { Label = "Baby Love", Setting = C("TunnelBearBabyCheck") }),
                    T("Stump Snail", "StumpSnailCheck", "LastStumpSnail", new DropOpt { Label = "Time", Choices = Kill, Setting = C("SnailTime") },
                        new NumOpt { Label = "Health %", Min = 0, Max = 100, Step = 0.01, Width = 70, Setting = C("InputSnailHealth") }, new SegOpt { Label = "Amulet", Choices = Amulet, Setting = C("ShellAmuletMode") }),
                    T("Commando Chick", "CommandoCheck", "LastCommando", new NumOpt { Label = "Level", Min = 3, Max = 25, Setting = C("ChickLevel") },
                        new DropOpt { Label = "Time", Choices = Kill, Setting = C("ChickTime") }, new NumOpt { Label = "Health %", Min = 0, Max = 100, Step = 0.01, Width = 70, Setting = C("InputChickHealth") }),
                    T("Coconut Crab", "CocoCrabCheck", "LastCocoCrab") } });
            g.Add(new TaskGroup(_s) { Title = "Mondo Chick", Glyph = "\uE823", Summary = "Every hour at :00", Items = new List<TaskItem> {
                T("Mondo Chick", "MondoBuffCheck", "LastMondoBuff", new SegOpt { Label = "Action", Choices = "Buff|Kill", Setting = C("MondoAction") },
                    new NumOpt { Label = "Stay (seconds)", Min = 0, Max = 900, Step = 10, Setting = C("MondoSecs") }, new DropOpt { Label = "Loot", Choices = "Left|Right|Random|Ignore", Width = 120, Setting = C("MondoLootDirection") }) } });
            g.Add(new TaskGroup(_s) { Title = "Blender and Shrine", Glyph = "\uE9F5", Summary = "Items to craft and donate", IsBlender = true });
            // collecting first, then fighting; the seasonal Beesmas group last among the collecting ones
            var order = new[] { "Dispensers", "Passes and machines", "Memory Match", "Blender and Shrine", "Beesmas", "Bug runs", "Bosses", "Mondo Chick" };
            g = g.OrderBy(x => Array.IndexOf(order, x.Title)).ToList();
            g.First(x => x.Title == "Dispensers").Heading = "Collect";
            g.First(x => x.Title == "Bug runs").Heading = "Fight";
            return g;
        }

        public List<SlotRow> Blender => Enumerable.Range(1, 3).Select(i => new SlotRow { Choices = BlendItems, Slot = "Slot " + i, Item = _s.For("Blender", "BlenderItem" + i), Amount = _s.For("Blender", "BlenderAmount" + i), Repeat = _s.For("Blender", "BlenderIndex" + i) }).ToList();
        public List<SlotRow> Shrine => Enumerable.Range(1, 2).Select(i => new SlotRow { Choices = ShrineItems, Slot = "Slot " + i, Item = _s.For("Shrine", "ShrineItem" + i), Amount = _s.For("Shrine", "ShrineAmount" + i), Repeat = _s.For("Shrine", "ShrineIndex" + i) }).ToList();
        public Badge ShrineBadge => _s.Get("Shrine", "ShrineCheck") == "1" ? new Badge { Text = "Active", Kind = "ok" } : new Badge { Text = "Idle", Kind = "muted" };
        public string ShrineHelp => "Switched on by the macro when a shrine item is set. Last donated: " + Format.Ago(_s.Get("Shrine", "LastShrine"));

        /// <summary>Respawn shortened by the monster respawn reduction; "Ready" once the time has passed.</summary>
        public void UpdateBosses(long? now = null) {
            long t = now ?? Format.Now;
            var red = Math.Min(99, Math.Max(0, _s.GetNumber("Collect", "MonsterRespawnTime", 0)));
            foreach (var b in Groups.First(x => x.HasBosses).Bosses) {
                var cd = Math.Floor(b.Secs * (1 - red * 0.01));
                long.TryParse(_s.Get("Collect", b.Key), out var last);
                double left = last <= 1 ? 0 : last + cd - t;
                b.Respawn = Format.Span(cd);
                if (left <= 0) b.Next.Show("Ready", "ok"); else b.Next.Show("in " + Format.Span(left), "muted");
                b.Last = last > 1 ? Format.Ago(last.ToString(), t) : "not yet";
                b.Changed();
            }
        }

        /// <summary>Called every 30 s while the page is shown: "last run" times and boss timers move on.</summary>
        public void Refresh() {
            UpdateBosses();
            foreach (var g in Groups) foreach (var i in g.Items) i.Refresh();
            OnPropertyChanged(nameof(ShrineHelp));
            UpdatePlanterTimers();
            UpdatePlanner();
        }

        // ---------------------------------------------------------------- why these planters (the engine's notes)
        public List<PlannerRow> PlannerRows { get; private set; } = new List<PlannerRow>();
        public bool HasPlanner => PlannerRows.Count > 0;
        public static string StatePath => System.IO.Path.Combine(Paths.Engine, @"settings\waggle_state.ini");

        /// <summary>The engine's latest look at each nectar (settings\waggle_state.ini [PlannerNectar]), in priority order.</summary>
        public void UpdatePlanner(string file = null, long? now = null) {
            var ini = new IniFile(file ?? StatePath);
            var rows = new List<PlannerRow>();
            for (int i = 1; i <= 5; i++) {
                var nectar = _s.Get("Planters", $"n{i}priority");
                if (string.IsNullOrEmpty(nectar) || nectar == "None") continue;
                var p = (ini.Get("PlannerNectar", nectar) ?? "").Split('|');
                if (p.Length < 5) { rows.Add(new PlannerRow { Nectar = nectar, Level = "—", Planted = "—", Minimum = _s.Get("Planters", $"n{i}minPercent") + "%", Decision = "Not checked yet", When = "" }); continue; }
                double.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lv);
                double.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var est);
                double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mn);
                rows.Add(new PlannerRow { Nectar = nectar, Level = lv.ToString("0") + "%", Planted = est > 0 ? "+" + est.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%" : "—",
                    Minimum = mn.ToString("0") + "%", Decision = p[3], When = Format.Ago(p[4], now ?? Format.Now), Below = lv + est < mn });
            }
            PlannerRows = rows;
            OnPropertyChanged(nameof(PlannerRows)); OnPropertyChanged(nameof(HasPlanner));
        }

        // ---------------------------------------------------------------- planters
        public bool AutoMode => _s.Get("Planters", "PlanterMode") == "2";
        public bool ManualMode => _s.Get("Planters", "PlanterMode") == "1";
        public List<PlanterSlot> PlanterTimers { get; private set; }
        public List<NectarRow> NectarRows { get; private set; }
        public bool NectarCustom => _s.Get("Planters", "nPreset") == "Custom";
        public List<ChipItem> PlanterChips { get; }
        public List<ChipItem> FieldChips { get; }
        public List<ManualSlot> ManualSlots { get; }
        public List<ChipItem> ManualChips { get; }
        public ICommand MoveNectarCommand { get; }

        void DrawNectars() {
            bool custom = NectarCustom;
            NectarRows = Enumerable.Range(1, 5).Select(i => new NectarRow { Index = i, Number = i.ToString(), Priority = _s.For("Planters", $"n{i}priority"), Min = _s.For("Planters", $"n{i}minPercent"),
                Custom = custom, CanUp = custom && i > 1, CanDown = custom && i < 5 }).ToList();
            OnPropertyChanged(nameof(NectarRows)); OnPropertyChanged(nameof(NectarCustom));
        }

        public void MoveNectar(int i, int dir) {
            int j = i + dir; if (j < 1 || j > 5) return;
            foreach (var k in new[] { "priority", "minPercent" }) {
                var a = _s.Get("Planters", $"n{i}{k}"); var b = _s.Get("Planters", $"n{j}{k}");
                _s.Set("Planters", $"n{i}{k}", b); _s.Set("Planters", $"n{j}{k}", a);
            }
            DrawNectars();
        }

        public void UpdatePlanterTimers(long? now = null) {
            long t = now ?? Format.Now;
            PlanterTimers = Enumerable.Range(1, 3).Select(i => {
                var name = _s.Get("Planters", "PlanterName" + i); var field = _s.Get("Planters", "PlanterField" + i);
                var harvest = (long)_s.GetNumber("Planters", "PlanterHarvestTime" + i, 2147483647);
                if (name == "None" || name == "" || harvest >= 2147483647) return new PlanterSlot { Slot = "Slot " + i, Empty = true };
                var nectar = _s.Get("Planters", "PlanterNectar" + i);
                var left = harvest - t; var est = _s.GetNumber("Planters", "PlanterEstPercent" + i, 0);
                return new PlanterSlot { Slot = "Slot " + i, Name = name, Sub = field + (!string.IsNullOrEmpty(nectar) && nectar != "None" ? " · " + nectar : ""),
                    Percent = est, Ready = left <= 0, LeftText = left <= 0 ? "Ready to harvest" : "Harvest in " + Duration(left),
                    HasEst = est > 0, EstText = $"Estimated nectar: {(int)Math.Round(est, MidpointRounding.ToEven)}%" };
            }).ToList();
            OnPropertyChanged(nameof(PlanterTimers));
        }

        static string Duration(double sec) {
            if (sec <= 0) return "0:00:00";
            var ts = TimeSpan.FromSeconds(Math.Floor(sec));
            return $"{(int)Math.Floor(ts.TotalHours)}:{ts.Minutes:00}:{ts.Seconds:00}";
        }
    }
}
