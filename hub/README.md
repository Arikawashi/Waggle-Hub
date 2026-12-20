# Waggle Hub: the hub program (C# and WPF)

The Waggle Hub window: `app\WaggleHub.Hub.exe`, built from this folder. `Waggle Hub.exe` (the launcher in the
repository root) starts it. Waggle Engine stays pure AutoHotkey v2 in `engine\`; the hub only talks to it.

It began as a prototype beside the PowerShell hub and replaced it page by page (the plan and the measurements
of each step are below). Since step 5 it is what opens when you start Waggle Hub.

The PowerShell hub it replaced was removed on 2026-12-20. Its theme lives on here as `Themes\Theme.xaml`; the
comments that say "port of ..." name the PowerShell file a part came from (see Git history).

Build with the .NET 10 SDK (modern C#); the program runs on .NET Framework 4.8, which is part of Windows, so
players install nothing. The build copies the program to `app\`, which is committed so the release zip has it:

```powershell
.\hub\build.ps1
.\app\WaggleHub.Hub.exe
```

Switches: `-AutoStart` (opened with Windows: press Start if "Also press Start" is on), `--no-phone-page` (do not
turn the phone page on at this start). Test switches, which never touch the engine, the phone page, the Startup
shortcut or the remembered page and log to `test.log` beside the program: `--selftest <folder>` (173 checks on
a copy of the settings; the real `wh_config.ini` is compared byte for byte before and after), `--snap <folder>`
with `--pages "Gather,Tasks"` / `--expand` (off-screen pictures, then exit), `--fps` (frame timing of 20 page
changes), `--bench` (a normal window for start-up timing), `--exit-after <s>`, `--offscreen`.
Normal runs write to `automation\launcher.log`, like the classic hub.

`engine\tests\Test-Engine.ps1` runs both hubs' self-tests; `scripts\release\Build-PublicRelease.ps1` refuses a release
when `app\WaggleHub.Hub.exe` is missing, older than its source or from another version.

## What is in it

| Part | State |
|---|---|
| Window, title bar, sidebar with all 11 pages, sliding gold bar, page entrance animation, status bar, toasts | Done |
| Theme | `Themes\Theme.xaml` (from the PowerShell hub, unchanged) |
| Home: status, chips, field / pattern / time left / hive, runtime, live game view, pre-flight, activity | Done (same rules and wording as the PowerShell hub) |
| Home: honey chart, quick settings, session numbers, Restart engine, auto-stop | Done (step 3) |
| Start / Pause / Stop | Done: pre-flight first, then the same `0x5550` message (1 / 2 / 3) to the engine's script window; opens the engine hidden with `WAGGLE_HUB=1` if needed |
| Settings | `SettingsStore` (port of `core\Config.ps1`): unsaved changes, Save / Discard bar, engine defaults read from `waggle_engine.ahk`, nothing written while the macro runs, engine restarted after a save, changes made by the engine picked up. Settings and Discord write through it (step 2). |
| Shared controls | `SettingRow`, `NumberBox`, `Dropdown`, `Segmented`, toggle and chip, bound in XAML with `{c:Setting Section, Key}` (step 1) |
| Window | Pages are built once and kept; position remembered in `launcher.ini` [Window] (shared with the classic hub since step 5); one copy only; asks to save unsaved changes on close (step 1) |
| About | Done (step 2): identity, creator links, project files, licence and credits, latest updates, Finished (from DONE.md), roadmap (from ROADMAP.md) |
| Settings | Done (step 2): general, Motion (launcher.ini, saved at once), hotkeys, reconnection with fallback servers, hive claim, auto-clicker, back up / restore (.zip, safety copy first), errors and debugging |
| Discord | Done (step 2): one-button webhook connect (clipboard, 3 minutes at most), connection settings with hidden webhook / token, test message and test report, phone commands, screenshot and ping chips, night announcements |
| Gather, Tasks (with Planters), Boost, Quests, Movement | Done (step 3): presets, profiles, field overview, pattern results and trial, pattern preview, task groups with counts, boss and planter timers, nectar order, manual planters, task priority, speed reader, walk-back routes |
| Ctrl+K search | Done (step 3): pages, every labelled setting, presets, profiles, documents; opens closed sections and hidden tabs to show a setting |
| Tools | Done (step 4): open with Windows (+ press Start), watchdog, game watchdog, auto-stop, phone page server (same page, PIN and lock-out), restart engine, bring Roblox to front, log, settings folder, picture check, calibrate, Path Recorder |
| Waggle AI | Locked, as in the PowerShell hub: says it is coming soon and offers the Discord server (step 4) |
| Hub behaviour | Done (step 4): opens the engine at start, presses Start when opened with Windows, first-start calibration, takes the focus back from the loading engine, remembers the last page, closes the engine with the hub (asks while the macro runs), engine and game watchdogs |
| Log | `automation\launcher.log` (step 5) |
| Splash screen | Not ported: the window is up in about half a second, and the slow first-start work (engine, calibration) now runs after it is shown |

Structure (MVVM, native WPF, no third-party packages):

- `Services\`: `Paths`, `IniFile`, `Native` (Windows calls), `EngineService` (engine protocol), `EngineLog` (log parsing and state, port of `Get-MacroState`), `Preflight` (port of `Get-PreflightChecks`)
- `ViewModels\`: `MainViewModel` (navigation, status bar, commands), `HomeViewModel`, small item view models
- `Views\`: XAML only, bound to the view models; code-behind holds only visual behaviour (title bar, animations)
- `Infrastructure\`: `ObservableObject`, `RelayCommand`, `Diagnostics` (test switches)

## Benchmark (measured 2026-12-17 on the development PC)

Same PC, same session, Roblox open, macro stopped, both hubs opening on Home at 1180 x 760.
Start-up time is measured from outside: from starting the program until its main window is visible and
not hidden (cloaked). Memory is read from the hub's own process 15 s after it opened.

| | PowerShell hub (`Waggle Hub.exe`) | C# prototype | Goal |
|---|---|---|---|
| Start-up, runs 2-5 (warm) | 3.00 to 3.04 s | 0.39 to 0.48 s | under 1.5 s |
| Start-up, first run (cold) | 4.21 s | 0.47 s | |
| Working set after 15 s | 220 to 233 MB | 107 to 111 MB | under 150 MB |
| Private memory after 15 s | 217 to 252 MB | 119 to 143 MB | |
| CPU time used in the first ~18 s | 4.7 to 5.7 s | 1.2 to 1.9 s | |
| Threads | 31 to 32 | 17 to 19 | |
| Page entrance animation | not measured | average frame 6.9 ms (146 fps on this monitor), 95% of frames under 10 ms, slowest 90.5 ms | 60 fps |
| Program file | PowerShell script started by a 10 KB launcher | 286 KB exe, no PowerShell or VBScript | native exe |

Notes, so the numbers are read fairly:

- The prototype has **only the Home page built**. Each page will add start-up time (pages can be built
  when first opened, as the PowerShell hub already does) and memory. Real numbers for the full hub are
  only known once more pages are moved.
- During the PowerShell runs the hub also started the engine (it does that at start-up). The prototype
  does not. Three more prototype runs with the engine already running gave 0.39 to 0.48 s and 108 to 111 MB.
- After 20 quick page changes (`--fps`), private memory was 161 MB (working set 114 MB): Home is rebuilt
  on every visit and the old views wait for garbage collection. Keeping each page's view after the first
  visit is the fix (planned in step 1 below).
- The slowest frame (90 ms) is the first build of the Home view, not the animation itself.
- The PowerShell hub's frame rate was not measured (it has no frame counter); no claim is made about it.
- The benchmark script is not in the repository; the method is described above.

## .NET version

| Option | Pros | Cons |
|---|---|---|
| **.NET Framework 4.8 / 4.8.1** (the target) | Part of Windows 10 and 11, so the exe runs everywhere with nothing to install; supported as long as Windows is; builds with tools already on every PC | Old C# compiler without an SDK (C# 5 here); no new .NET features |
| **.NET 10 (LTS, supported to Nov 2028)** | Current C#, faster runtime, better high-DPI support | Users need the .NET 10 Desktop Runtime, or the app ships it inside (self-contained, roughly 150 MB; WPF cannot be trimmed); needs the .NET 10 SDK to build (not installed on this PC) |
| .NET 8 | | Support ended Nov 2026: not an option |

Decision (2026-12-18): **.NET Framework 4.8** for the shipped hub, built with the .NET 10 SDK (10.0.405).
Reason: ship on .NET Framework 4.8 (no runtime download for players, which
matters for a macro people install themselves), and build it with a modern compiler (.NET 10 SDK
targeting `net48`) so the code can use current C#. Moving to .NET 10 later is a project-file change.

The engine stays pure AutoHotkey v2 (decided 2026-12-18); only the hub moves to C#.

## Migration plan (page by page)

The PowerShell hub stayed the release until the C# hub had every page (step 5). It is removed one version later,
after a real gathering run with the C# hub.

1. **Foundation** (done 2026-12-18): settings store with the same rules (nothing written while the macro
   runs, unsaved changes, Save / Discard bar), shared controls (row, toggle, number, dropdown, segmented,
   chips), pages kept after the first visit, window position memory, single-instance lock. The Ctrl+K
   palette moves to step 3, once there are settings pages to search.
   After step 1 (3 runs, same method): window shown 0.48 to 0.56 s, working set 106 to 110 MB; 20 quick
   page changes: average frame 5.9 ms, slowest 45.2 ms (was 90.5 ms), private memory 102 MB (was 161 MB).
2. **Simple pages first** (done 2026-12-18): About, Settings, Discord, each checked against the PowerShell
   page with side-by-side pictures. The self-test grew to 63 checks (page controls write the right keys,
   Motion is saved at once, backup leaves out offsetcheck, restore refuses a zip without wh_config.ini and
   never writes outside the settings folder, Discord status / commands / hidden webhook, connect and
   disconnect refused while the macro runs); no request is sent to Discord by the test.
   After step 2 (3 runs): window shown 0.43 to 0.50 s, working set 102 to 105 MB; 20 quick page changes:
   average frame 5.9 ms, slowest 45.2 ms; first visit to About / Settings / Discord 98 to 120 ms each.
   Not tried for real yet: Connect with a real webhook, the test message and test report buttons, and
   restoring a real backup (they would post to Discord or replace the real settings).
3. **Automation pages** (done 2026-12-18): Movement, Boost, Quests, Tasks with Planters, Gather, then the rest
   of Home (quick settings, honey chart, session numbers, Restart engine, auto-stop) and the Ctrl+K search.
   Self-test: 110 checks (47 new), on a copy of the settings, with engine commands sent to a fake and
   profiles written only to a temporary folder; the real wh_config.ini and the real profiles folder are
   compared before and after. Engine tests: 35 passed.
   Bugs found on the way: dropdowns inside lists ignored their width (WPF ranks a value set in a control's
   constructor above a template value) and the nectar minimum lost its % sign; both fixed and checked.
   After step 3 (3 runs): window shown 0.51 to 0.61 s, working set 103 to 104 MB; with Home and all 8
   ported pages built: working set 119 to 120 MB, private 117 to 119 MB (PowerShell hub: 220 to 233 MB).
   First visit: Quests 34-44 ms, Movement 47-55, Settings 67-69, Discord 79-81, About 94-96, Boost 111-119,
   Gather 132, Tasks 207-208 ms. 20 quick Home/Gather changes: average frame 6.5 ms, slowest 65 ms.
4. **Tools and Waggle AI** (done 2026-12-18), plus the hub behaviour that was left: both watchdogs, start-up
   (engine, auto-start, first calibration, focus), remembered page and closing. Self-test: 150 checks (40 new),
   with fakes for the engine, Roblox and the tools; the phone page answered one real request on this PC only
   (127.0.0.1, a free port); the Startup shortcut was tried only as a file in the temporary folder. A `--bench`
   switch keeps benchmark runs from touching the engine, the phone page, the Startup shortcut or the remembered page.
   After step 4 (3 runs): window shown 0.51 to 0.59 s, working set 104 MB; with Home and all 9 other pages built:
   working set 121 to 123 MB, private 118 to 121 MB. Tools first visit 60 to 66 ms.
5. **Switch-over** (done 2026-12-18): source moved from `prototype\WaggleHub.Wpf` to `hub\`, the program to
   `app\WaggleHub.Hub.exe`. `Waggle Hub.exe` and `WaggleHub.vbs` start it; `-Classic` or `Hub=Classic` start the
   classic hub, which is also used when the program is missing (all five cases tried with stand-in programs).
   The hub now has the real title, the classic hub's lock (`Local\WaggleHub.Launcher`), its window section and
   its log. One real start through `Waggle Hub.exe`: window shown at 0.85 s, the engine opened hidden, a second
   start brought the open window forward, closing closed the engine; the macro was not started.
   Found and ported on the way: the carry-over of older installs (nm_config.ini, old route and pattern
   folders) that the classic hub does at start (4 more self-test checks, 154 in all), and its taskbar identity.
   Still to do before the classic hub is removed (next version): **a live gathering run with the new hub**, which
   the user starts and watches, and the phone page tried from a phone.

Each step ends with: the self-tests passing, the 35 engine tests passing, a benchmark against this table,
and one live gathering run that the user starts and watches.

## Licence

GPL-3.0, like the rest of Waggle Hub. Copyright (C) Arikawashi. No third-party packages are used.
