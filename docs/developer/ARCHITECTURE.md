# Waggle Hub: architecture

How the pieces fit together. For running and changing the engine day to day, see [ENGINE_GUIDE.md](ENGINE_GUIDE.md).

## The two halves

```
Waggle Hub.exe ──► app\WaggleHub.Hub.exe (C# + WPF, source hub\)  the window the player sees
                     │  Services\EngineService.cs  starts / stops the engine (message 0x5550)
                     │  Services\EngineLog.cs      reads the engine's state from debug_log.txt
                     │  Services\SettingsStore.cs  reads and writes engine\settings\wh_config.ini
                     │  Views\*.xaml               the pages
                     ▼
engine\runtime\AutoHotkey32.exe engine\core\waggle_engine.ahk    hidden, does the playing
                     │  core\gathering.ahk  core\walking.ahk  core\planters.ahk   parts of the engine,
                     │  core\quests.ahk  core\reconnect.ahk  core\night.ahk      included at its end
                     ├─ core\Heartbeat.ahk        restarts the engine if it stops answering
                     ├─ core\background.ahk       reads buffs, night, health in the background
                     ├─ services\Status.ahk       debug log, Discord messages and commands
                     └─ services\StatMonitor.ahk  hourly honey report (includes WaggleReport.ahk)
```

The hub never presses game keys. Everything in the game is done by the engine.

## How the hub talks to the engine

| Direction | How | What |
| --- | --- | --- |
| Hub → engine | environment variable `WAGGLE_HUB=1`, set before the engine starts | hub mode: the engine window stays hidden, the debug log is always on |
| Hub → engine | window message `0x5550` to the window titled `Waggle Hub engine` | 1 start, 2 pause, 3 stop (the same message the Discord remote uses) |
| Hub → engine | `engine\settings\wh_config.ini`, one key at a time | settings; refused while the macro runs |
| Engine → hub | `engine\settings\debug_log.txt`, lines `[MM/dd][HH:mm:ss] State: objective` | what the macro is doing; the hub works out Running / Paused / Stopped from `Begin: Macro`, `End: Macro` and `Startup: UI` |
| Engine → hub | `engine\settings\honey_history.csv` | the honey graph |

The engine's helper scripts talk to it with the messages registered at the top of `core\waggle_engine.ahk` (`0x5550`–`0x5559`) and find each other by window title (`Status.ahk ahk_class AutoHotkey`).

## Folders

| Folder | What is in it | Who uses it |
| --- | --- | --- |
| `engine\core` | `waggle_engine.ahk` (the macro), `background.ahk`, `Heartbeat.ahk` | started by the hub / the engine |
| `engine\services` | `Status.ahk`, `StatMonitor.ahk`, `WaggleReport.ahk` | started by the engine |
| `engine\tools` | `Calibrate.ahk`, `PictureCheck.ahk`, `PathRecorder.ahk` | started from the hub's Tools page |
| `engine\tools\diagnostics` | `ImageCheck.ahk`, `OffsetCheck.ahk`, `QuestCheck.ahk` | run by hand when something can't be seen |
| `engine\runtime` | `AutoHotkey32.exe`, `AutoHotkey64.exe` (v2.0) | everything above |
| `engine\lib` | shared code by purpose: `movement` (walking), `roblox` (game window, menus, inventory), `vision` (GDI+, picture search, text recognition), `communication` (Discord), `data` (JSON, setting enums, memory match), `utilities` | `#Include`d, also by the scripts the engine builds while it runs |
| `engine\navigation\paths` | 91 routes, `<kind>-<place>.ahk` (`gtf` field, `gtb` booster, `gtc` collect, `gtp` planter, `gtq` quest giver, `wf` walk from field, `wb` walk back) | read at engine start |
| `engine\navigation\patterns` | 12 gathering patterns, plus any the player adds | read at engine start |
| `engine\assets\images` | the pictures the engine looks for, as `bitmaps.ahk` files per area, plus `calibrated\` | `#Include`d by the engine |
| `engine\data` | `beesmas.txt`: `1` while the Beesmas event is on, `0` otherwise | read from GitHub at engine start |
| `engine\settings` | the player's own data: `wh_config.ini`, logs, `backups\`, debug pictures | not in git, never in a release |
| `engine\docs` | ROADMAP, DONE, WAGGLE_CHANGES, this file, ENGINE_GUIDE | the hub's About page reads ROADMAP and DONE |
| `engine\tests` | regression suite, settings safety test, benchmark | run by hand and by the release build |
| `engine\ai` | `guide.md`, the Waggle AI's built-in knowledge | the hub |

Every engine script sets its working folder to `engine\` (`SetWorkingDir A_ScriptDir "\.."`), so a script must sit exactly one folder below `engine\` (the diagnostics, two folders down, use `"\..\.."`). Paths inside scripts are relative to `engine\`.

## Settings

- `nm_importConfig` in `core\waggle_engine.ahk` holds every setting with its default. At start it reads `settings\wh_config.ini` over the defaults, then writes the whole file back so new settings appear.
- The rewrite goes to `wh_config.ini.tmp` first and is swapped in, so a crash can't leave half a file.
- A file with at least half the expected settings is healthy and is copied to `settings\backups\wh_config.last-good.ini`. A file cut shorter than that is kept as `backups\wh_config.damaged-<time>.ini`, and the last good copy is loaded instead.
- The hub changes one key at a time with `WritePrivateProfileString`, and only while the macro is stopped.
- Older installs: the hub moves `nm_config.ini` to `wh_config.ini`, and files from the old `paths\` and `patterns\` folders into `navigation\`, once, at start (`hub\Services\Migration.cs`; the classic `WaggleHub.ps1` does the same). A file that already exists in the new place is never overwritten.

## Logs

| File | Written by | Size limit |
| --- | --- | --- |
| `settings\debug_log.txt` | Status.ahk (and Heartbeat.ahk for recoveries) | trimmed to 4 MB when it passes 8 MB |
| `settings\debug_shots\` | the engine, on a missed walk back, failed reset or stuck gather | newest 30 kept |
| `settings\honey_history.csv` | the engine, every 5 minutes | small |
| `settings\startup_profile.txt` | the engine, only with `WAGGLE_PROFILE=1` | one start |

Discord webhooks and bot tokens are settings, never written to the log.

## Outside services

- **Discord** (optional): the player's own webhook or bot, set on the Discord page.
- **Beesmas switch**: the engine reads `engine/data/beesmas.txt` (`1` on, `0` off) from Waggle Hub's GitHub. If it can't be read (offline, or the repository isn't public yet), the tasks are on from 10 December to 10 January. A player can still switch Beesmas on by hand for a number of days.
- Nothing else is downloaded. The engine's own updater was removed; updates are announced on Discord and GitHub.

## Tests

`engine\tests\Test-Engine.ps1` is the regression suite. It needs no game and changes nothing. The release build (`scripts\release\Build-PublicRelease.ps1`) runs it and stops on any failure. What it covers, and what it can't, is in [ENGINE_GUIDE.md](ENGINE_GUIDE.md#tests).
