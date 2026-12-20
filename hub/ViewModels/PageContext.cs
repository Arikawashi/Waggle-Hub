// What a page needs from the hub: settings, toasts, the macro state and engine commands. Copyright (C) Arikawashi. GPL-3.0.
using System;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class PageContext {
        public SettingsStore Store;
        public Action<string, string> Toast = (t, k) => { };
        public Func<MacroState> State = () => new MacroState();
        public Func<EngineCommand, bool> Send = c => false;
        public Func<bool> RobloxOpen = () => RobloxWindow.Find() != null;
        public bool Locked => State().Locked;
    }
}
