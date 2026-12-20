// Pages that have not moved to the C# hub yet. Copyright (C) Arikawashi. GPL-3.0.
using WaggleHub.Infrastructure;

namespace WaggleHub.ViewModels {
    public sealed class PlaceholderViewModel : ObservableObject {
        public string Title { get; private set; }
        public string Glyph { get; private set; }
        public string Message { get; private set; }
        public PlaceholderViewModel(string title, string glyph, bool locked) {
            Title = title; Glyph = glyph;
            Message = locked
                ? "Waggle AI is coming soon. Join the Waggle Duck Discord server for news."
                : "This page is not built yet.";
        }
    }
}
