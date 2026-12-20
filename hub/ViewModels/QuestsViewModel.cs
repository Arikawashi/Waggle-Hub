// Quests page. Copyright (C) Arikawashi. GPL-3.0.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class QuestTask { public string Text { get; set; } public bool Done { get; set; } }

    public sealed class QuestCard : ObservableObject {
        readonly SettingsStore _store;
        public QuestCard(SettingsStore store, string name, string key, bool interrupt, string last) {
            _store = store; Name = name; Key = key; HasInterrupt = interrupt; LastKey = last;
            On = store.For("Quests", key + "QuestCheck");
            On.PropertyChanged += (s, e) => { OnPropertyChanged(nameof(IsOn)); OnPropertyChanged(nameof(Waiting)); };
            Interrupt = store.For("Quests", key + "QuestGatherInterruptCheck");
            store.For("Quests", key + "QuestProgress").PropertyChanged += (s, e) => Refresh();
            if (last != null) store.For("Quests", last).PropertyChanged += (s, e) => OnPropertyChanged(nameof(LastText));
            Refresh();
        }
        public string Name { get; }
        public string Key { get; }
        public bool HasInterrupt { get; }
        public string LastKey { get; }
        public bool HasLast => LastKey != null;
        public Setting On { get; }
        public bool IsOn => On.Value == "1";
        /// <summary>On, but the engine has not read this giver's quest yet.</summary>
        public bool Waiting => IsOn && !HasProgress;
        public string WaitingText => "Waiting: progress shows after the macro next talks to " + Name + ".";
        public Setting Interrupt { get; }
        public string LastText => LastKey == null ? "" : "Last turned in: " + Format.Ago(_store.Get("Quests", LastKey));

        public bool HasProgress { get; private set; }
        public string Title { get; private set; }
        public int DoneCount { get; private set; }
        public int TaskCount { get; private set; }
        public string CountText => $"{DoneCount} of {TaskCount} tasks done";
        public List<QuestTask> Tasks { get; private set; } = new List<QuestTask>();

        static readonly Regex Complete = new Regex(@":\s*Complete$");

        /// <summary>The engine writes "QuestName|task: Complete|task: Incomplete".</summary>
        public void Refresh() {
            var raw = _store.Get("Quests", Key + "QuestProgress") ?? "";
            var parts = raw.Split('|').Where(p => p != "").ToList();
            HasProgress = !(raw == "" || raw == "Unknown" || parts.Count < 2);
            if (HasProgress) {
                Title = parts[0];
                Tasks = parts.Skip(1).Select(t => new QuestTask { Text = t, Done = Complete.IsMatch(t) }).ToList();
                TaskCount = Tasks.Count; DoneCount = Tasks.Count(t => t.Done);
            } else { Title = ""; Tasks = new List<QuestTask>(); TaskCount = 0; DoneCount = 0; }
            foreach (var n in new[] { nameof(HasProgress), nameof(Title), nameof(Tasks), nameof(TaskCount), nameof(DoneCount), nameof(CountText), nameof(Waiting) }) OnPropertyChanged(n);
        }
    }

    public sealed class QuestsViewModel : ObservableObject {
        public QuestsViewModel(PageContext ctx) {
            var s = ctx.Store;
            Cards = new List<QuestCard> {
                new QuestCard(s, "Polar Bear", "Polar", true, null), new QuestCard(s, "Honey Bee", "Honey", false, null),
                new QuestCard(s, "Black Bear", "Black", false, "LastBlackQuest"), new QuestCard(s, "Brown Bear", "Brown", false, "LastBrownQuest"),
                new QuestCard(s, "Bucko Bee", "Bucko", true, null), new QuestCard(s, "Riley Bee", "Riley", true, null) };
        }
        public List<QuestCard> Cards { get; }
    }
}
