// The two watchdogs. Their actions are passed in,
// so the self-test runs them with fakes and a made-up clock. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Linq;

namespace WaggleHub.Services {
    /// <summary>
    /// If the engine closes by itself while the macro was running (crash, killed), open it again and press Start.
    /// A stop (F3, hub Stop, an error stop) writes "End: Macro" to the log, so it is never undone. The engine reloads itself
    /// on Stop, so it has to be gone for 12 s before it counts. At most 3 restarts an hour; Tools can switch it off.
    /// </summary>
    public sealed class EngineWatchdog {
        public bool UserStopped;   // Stop pressed in the hub (never restart then)
        public bool Closing;
        bool _wasActive;
        DateTime? _goneSince;
        readonly List<DateTime> _restarts = new List<DateTime>();
        public Func<bool> Enabled = () => true;
        public Func<string> LastLogLine = () => "";
        public Action Restart = () => { };          // open the engine and press Start once it answers
        public Action<string, string> Toast = (t, k) => { };

        public void Tick(MacroState st, DateTime now) {
            bool active = st.State == "Running" || st.State == "Paused";
            if (st.Open) {
                if (active && !_wasActive) UserStopped = false;   // a new run (hub Start or F1)
                _goneSince = null; _wasActive = active; return;
            }
            if (!_wasActive) return;
            if (!_goneSince.HasValue) { _goneSince = now; return; }
            if ((now - _goneSince.Value).TotalSeconds < 12) return;
            _wasActive = false; _goneSince = null;
            if (UserStopped || Closing || (LastLogLine() ?? "").StartsWith("End: Macro", StringComparison.OrdinalIgnoreCase)) return;
            if (!Enabled()) { App.Log("Watchdog: engine closed while running (watchdog off)"); return; }
            _restarts.RemoveAll(t => t <= now.AddHours(-1));
            if (_restarts.Count >= 3) {
                App.Log("Watchdog: gave up (3 restarts in an hour)");
                Toast("The engine keeps closing (3 times in an hour), so the watchdog stopped restarting it. Check the log on Home.", "error");
                return;
            }
            _restarts.Add(now);
            App.Log("Watchdog: engine closed while running; restarting it");
            Restart();
            Toast("The engine closed by itself. The watchdog restarted it.", "warn");
        }
    }

    /// <summary>
    /// If the Roblox picture stops changing for 5 minutes while the macro runs (a frozen game), close Roblox; the engine
    /// reconnects by itself. Checked every 30 s; a hung window counts without taking its picture. At most 2 times an hour.
    /// </summary>
    public sealed class GameWatchdog {
        byte[] _prev;
        DateTime? _since;
        readonly List<DateTime> _restarts = new List<DateTime>();
        bool _gaveUp;
        public Func<bool> Enabled = () => true;
        /// <summary>The Roblox window right now: null when closed or minimised; Hung; Thumb (null when no picture).</summary>
        public Func<(bool Hung, byte[] Thumb)?> Look = () => null;
        public Action CloseRoblox = () => { };
        public Action<string, string> Toast = (t, k) => { };

        public void Tick(MacroState st, int tick, DateTime now) {
            if (st.State != "Running" || !Enabled()) { _prev = null; _since = null; return; }
            if (tick % 30 != 0) return;
            var look = Look();
            if (look == null) { _prev = null; _since = null; return; }
            bool moved;
            if (look.Value.Hung) moved = false;
            else {
                if (look.Value.Thumb == null) return;
                moved = _prev == null || Native.ThumbDiff(_prev, look.Value.Thumb) >= 0.1;   // a frozen game gives exactly the same picture (0)
                _prev = look.Value.Thumb;
            }
            if (moved) { _since = null; return; }
            if (!_since.HasValue) { _since = now; return; }
            if ((now - _since.Value).TotalMinutes < 5) return;
            var why = look.Value.Hung ? "not responding" : "picture unchanged";
            _since = null; _prev = null;
            _restarts.RemoveAll(t => t <= now.AddHours(-1));
            if (_restarts.Count >= 2) {
                if (!_gaveUp) {
                    _gaveUp = true;
                    App.Log($"Game watchdog: Roblox {why} for 5 min again; not closing it (2 times in the last hour already)");
                    Toast("Roblox looks frozen again. The game watchdog already restarted it twice this hour, so it left it alone.", "error");
                }
                return;
            }
            _gaveUp = false;
            _restarts.Add(now);
            App.Log($"Game watchdog: Roblox {why} for 5 min; closing it so the engine reconnects");
            CloseRoblox();
            Toast("Roblox was frozen for 5 minutes, so the game watchdog closed it. The engine reconnects by itself.", "warn");
        }
    }
}
