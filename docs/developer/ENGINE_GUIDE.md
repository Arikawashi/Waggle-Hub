# Waggle Engine: guide for changing it

For how the pieces fit together, see [ARCHITECTURE.md](ARCHITECTURE.md).

## Before you change anything

1. Stop the macro. Never edit `settings\wh_config.ini` while it runs: the engine writes the whole file back.
2. Run the regression suite and keep the result to compare with:

   ```powershell
   powershell -ExecutionPolicy Bypass -File engine\tests\Test-Engine.ps1
   ```

3. Mark every change in engine code with a `[Waggle]` comment, and list larger changes in [WAGGLE_CHANGES.md](WAGGLE_CHANGES.md). The engine is GPL-3.0: keep the copyright header at the top of every file.

## Rules that must not be broken

- The walk back to the hive is always by walking. Never switch the return to Reset; fix the route instead.
- No new walking in the game (such as walking the hive row) without the player's OK.
- The hive slot is the player's setting. Nothing resets it on its own.
- No reading game memory, nothing that hides from anti-cheat, nothing that hides a VM.
- Discord webhooks and tokens are never written to a log, a picture or the screen.

## Common jobs

| Job | Where |
| --- | --- |
| A route is wrong | `navigation\paths\<kind>-<place>.ahk`. Record a new one with Tools → Path Recorder, then play it in the game. The route list the engine expects is `path_names` in `nm_importPaths` (`core\waggle_engine.ahk`); the suite checks every file on it exists. |
| A new gathering pattern | Put it in `navigation\patterns\`. The engine checks it at start and asks once before trusting a pattern it didn't ship with. |
| A picture no longer matches | Tools → Calibrate pictures (with the game open), or re-capture it with the scripts in `automation\`. `tools\PictureCheck.ahk` reports which pictures are found. |
| A new setting | Add it with its default to the right section in `nm_importConfig`; the hub reads the list from there. Add the control to the hub page. |
| A new engine script | One folder below `engine\` (it must start with `SetWorkingDir A_ScriptDir "\.."` and `#Include "%A_ScriptDir%\..\lib"`), and add it to the required files in `tests\Test-Engine.ps1`. |
| A new picture | Add it to the `bitmaps.ahk` of its area in `assets\images\<area>\`. |
| Beesmas starts or ends | Set `engine\data\beesmas.txt` to `1` or `0` and push it to GitHub. Every engine reads it at start. |

## Running the engine without the hub

```powershell
engine\runtime\AutoHotkey32.exe engine\core\waggle_engine.ahk
```

Without `WAGGLE_HUB=1` the original engine window is shown. Normally start Waggle Hub instead.

## Measuring

- **Startup profile:** start Waggle Hub with `WAGGLE_PROFILE=1` set, and the engine writes how long each loading stage took to `engine\settings\startup_profile.txt`:

  ```powershell
  $env:WAGGLE_PROFILE = '1'; Start-Process '.\Waggle Hub.exe'
  ```

  Measured 2026-12-17 on the developer PC: ready after 3.6 s; settings, routes and patterns under 50 ms; picture decoding 1.25 s; the hidden window's planter controls about 1.8 s.
- **Benchmark:** `engine\tests\Measure-Engine.ps1` restarts the hub and records the time to the hub window and to the engine window, idle CPU and memory, the Picture check time (Roblox open) and the log size in `tests\benchmarks\results.csv`. It refuses to run while the macro runs.

## Tests

`engine\tests\Test-Engine.ps1` (about 15 s, no game needed, changes nothing):

| Check | What it proves |
| --- | --- |
| files | the required engine files exist |
| scripts | every engine script loads (`/validate`), so every `#Include` resolves |
| powershell | every `.ps1` in the repository parses |
| xaml | the hub's XAML files are well-formed |
| folders | every folder the engine lists files from exists and holds files |
| routes | every route on the engine's list exists; no old-format route or pattern |
| pictures | every picture file named literally in engine code exists |
| hub links | every engine file the hub opens or starts exists |
| docs | relative links in the Markdown files resolve |
| secrets | no Discord webhook or token in a tracked file; settings files are git-ignored |
| settings | `tests\configuration\Test-ConfigRecovery.ps1`: healthy, cut short, empty, damaged without a backup, missing |
| migration | an old `nm_config.ini` and old route/pattern folders carry over, without overwriting newer files |
| hub | the hub's own self-test: every page builds, bindings, states, presets |

What it can't prove: anything in the game. Walking, gathering, converting, reconnecting, start/pause/stop timing and the heartbeat's live recovery need a real run. Pictures found by names built at run time are checked by `tools\PictureCheck.ahk` with the game open.

## Releasing

```powershell
powershell -File scripts\release\Build-PublicRelease.ps1
```

It refuses uncommitted changes, runs the regression suite and the hub self-test, reads the version from `config\version.json`, and builds the zip from the last commit (so the player's settings are never in it).
