// Small view models for lists and badges. Copyright (C) Arikawashi. GPL-3.0.
using System;
using WaggleHub.Infrastructure;

namespace WaggleHub.ViewModels {
    /// <summary>A coloured status chip. Kind: ok / warn / err / info / muted / gold / purple.</summary>
    public sealed class Badge : ObservableObject {
        string _text = "", _kind = "muted";
        public string Text { get { return _text; } set { Set(ref _text, value); } }
        public string Kind { get { return _kind; } set { Set(ref _kind, value); } }
        public void Show(string text, string kind) { Text = text; Kind = kind; }
    }

    public sealed class NavItem : ObservableObject {
        bool _selected;
        public string Name { get; set; }
        public string Glyph { get; set; }
        /// <summary>Group heading shown above this item (OVERVIEW / AUTOMATION / SYSTEM), or null.</summary>
        public string GroupHeader { get; set; }
        public bool Locked { get; set; }
        public bool IsSelected { get { return _selected; } set { Set(ref _selected, value); } }
    }

    public sealed class CheckItem {
        public string Name { get; set; }
        /// <summary>ok / fail / soft (covered: Start fixes it) / info / skip</summary>
        public string Kind { get; set; }
        public string Detail { get; set; }
        public string Fix { get; set; }
        public string Note { get; set; }
        public string ToolTip { get; set; }
        public bool ShowDetail { get { return Kind == "fail"; } }
        public bool HasFix { get { return ShowDetail && !string.IsNullOrEmpty(Fix); } }
    }

    public sealed class ActivityItem {
        public string Time { get; set; }
        public string Text { get; set; }
        /// <summary>error / warn / ok / session / info</summary>
        public string Kind { get; set; }
        public int Repeats { get; set; }
        public bool Repeated { get { return Repeats > 1; } }
        public string RepeatText { get { return "x" + Repeats; } }
        public DateTime? Stamp;
    }
}
