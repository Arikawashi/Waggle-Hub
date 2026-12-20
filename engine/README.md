# Waggle Engine

The part of Waggle Hub that plays the game. Waggle Hub starts it hidden and controls it; players never open it directly.

Written in AutoHotkey v2 (the runtime is in `runtime\`). It started from an earlier GPL-3.0 macro and is GPL-3.0 ([LICENSE.md](LICENSE.md); credits in [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)).

| Folder | What is in it |
| --- | --- |
| `core\` | the macro (`waggle_engine.ahk`), background checks, heartbeat |
| `services\` | status log and Discord, hourly honey report |
| `tools\` | picture calibration and check, path recorder, planter timers; `diagnostics\` |
| `runtime\` | AutoHotkey v2.0 (32- and 64-bit) |
| `lib\` | shared code: `movement`, `roblox`, `vision` (pictures, text recognition), `communication` (Discord), `data`, `utilities` |
| `navigation\` | `paths\` (routes) and `patterns\` (gathering patterns) |
| `assets\images\` | the pictures the engine looks for |
| `settings\` | the player's settings, logs and backups (not in git) |
| `..\docs\` | the project's documents (developer, public and, in the Developer Edition, private) |
| `tests\` | regression suite and benchmark |

- How it fits together: [docs/developer/ARCHITECTURE.md](../docs/developer/ARCHITECTURE.md)
- Changing it and testing it: [docs/developer/ENGINE_GUIDE.md](../docs/developer/ENGINE_GUIDE.md)
- What Waggle changed from the original: [docs/developer/WAGGLE_CHANGES.md](../docs/developer/WAGGLE_CHANGES.md)
- Open and finished work (Developer Edition only): `docs\private\ROADMAP.md` and `docs\private\DONE.md`
