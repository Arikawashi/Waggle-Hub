# Waggle Hub: changes to the original engine (v1.1.2)

Waggle Hub's engine is a modified version of an earlier GPL-3.0 macro (credits in THIRD_PARTY_NOTICES.md, licence in LICENSE.md). If you share it, you must share the source code under the same license.

All changed code in `core/waggle_engine.ahk` is marked with `[Waggle]`.

## Reset-loop fix

- **Screen offset finder** (`lib/roblox/Roblox.ahk`): if the original "Pollen" text picture doesn't match (the current game draws it 1px bigger), `WaggleFindPollenBoxTop` finds the cream Pollen label box by its shape and derives the same offset.
- **Reset-loop guard** (`nm_Reset`): after 3 failed resets, if the screen still can't be read, the macro stops and explains why. In every other case it gives up after 20 resets instead of looping forever.
- **`tools/diagnostics/OffsetCheck.ahk`**: a diagnostic that sends no keys or clicks. It reports what the macro sees at the top of the game into `settings/offsetcheck/`.

## Smarter movement: walk back instead of resetting

The original engine walks back to the hive after gathering in a field, but after every other task (dispensers, machines, boosters, planters) it resets the character to get back. Waggle Hub can walk back from those too.

- **Walk-back paths:** `navigation/paths/wb-<type>-<location>.ahk`, where type is `gtc` (collect/dispenser), `gtb` (field booster) or `gtp` (planter). Example: `wb-gtc-clock.ahk`. They load automatically when the macro starts.
- **When it's used:** the next time the macro would reset, it first runs the walk-back path for the last task. It then looks for the hive the same way it does after a field walk-back.
  - **Hive found:** no reset is needed.
  - **Hive not found:** the macro resets as normal.
- **Safety:**
  - It's never used after the character dies.
  - A path that fails 3 times in a row switches itself off. Results are in `settings/walkback_stats.ini`; set `streak=0` there to switch a path back on.
- **Turning it off:** set `WalkBackFromTasks=0` under `[Settings]` in `settings/wh_config.ini`.

## Path Recorder

The Path Recorder (Waggle Hub > Movement) is a small tool that records your movement in Bee Swarm (F6 to start and stop) and saves it as a path file. It's meant for creating walk-back paths.

### How to test a recorded path

1. (Needs the hub's path tester, which isn't built yet: the classic window's **Misc > Test Paths/Patterns** is no longer shown.)
2. Set Test 1 to the task's `gtc-…` path, and Test 2 to the new `wb-…` path.
3. Turn on Reset and run a few cycles.
4. Each cycle should end at your hive with the "Make Honey" prompt showing.

## Launcher 2.0 support
- `core\waggle_engine.ahk`: `WalkBackFromTasks` added to the `[Settings]` defaults. The macro rewrites wh_config.ini on startup and drops keys it doesn't know, so before this the launcher's "Walk back after tasks" switch was lost on the next start.

## Hub mode (Waggle Hub runs the macro on its own)
- `core\waggle_engine.ahk`: when started with the environment variable `WAGGLE_HUB=1` (Waggle Hub does this), the settings window is created but never shown, "Show on pause" is ignored, the original updater is skipped (it would replace Waggle's files with the plain original), and the tray icon becomes the Waggle Hub icon. Hotkeys (F1/F2/F3 by default), the tray menu and the remote messages work as before. In hub mode the window's close button only hides it (the hub's Tools page can show it again for the extra tools). Started without the variable, it behaves exactly like the original.
- Folders: the macro now lives in `WaggleHub\engine` (was `WaggleMacro`); the hub is `WaggleHub\WaggleHub.ps1` (was `WaggleLauncher\WaggleLauncher.ps1`).

## Screen check fix (2026-12-13)
- `lib/roblox/Roblox.ahk` `WaggleFindPollenBoxTop`: the game now draws the Pollen label box neutral grey-white (about 217,218,219) instead of warm cream, and the original "Pollen" picture no longer matches at all. The old colour test (red >= blue) rejected the whole box, so the screen offset could not be found (a cause of the reset loop). A pixel now counts as "light" when red and green are above 190, blue above 160, and blue at most 20 above red. Tested on the live game with `OffsetCheck.ahk`: `GetYOffset -> 22 fail=0`. The hub's pre-flight check uses the same rule (`core\Native.ps1`).

## Only Waggle Hub on screen (2026-12-13)
- On-screen text that named the original macro now says "Waggle Hub": message boxes, problem checks, the Discord help and report text, and the stats picture. The engine's hidden window is titled "Waggle Hub engine". The GPL license headers, the original update dialog (never opened in hub mode) and internal names (registry key, file names) are unchanged.
- The engine's classic window is never shown: the hub has no button for it, and in hub mode its close button only hides it.

## 2026-12-13: stuck detection and picture check
- `core/waggle_engine.ahk` (nm_GoGather): if the bag has not grown for 4 minutes while below the bag limit, gathering stops with "Stuck: bag unchanged for 4 min" and the character resets instead of walking back. Marked `[Waggle]`.
- New `tools/PictureCheck.ahk`: diagnostic only. Takes one PrintWindow picture of the Roblox window (no keys, no activation), searches every stored picture at tolerance 2 / 20 / 50, filters noise, tests the hive "Make Honey" banner, and writes `settings/picturecheck/report.txt`, `report.csv` and `screen.png`.
- New `assets/images/inventory/waggle_bitmaps.ahk`, included after `inventory/bitmaps.ahk`: item-name pictures re-captured from the live game for Ticket, Sprinkler Builder, Gumdrops, Coconut, Stinger, Micro-Converter, Honeysuckle and Whirligig. The stored ones no longer matched (300-600 of 5,768 pixels off; the game draws item names differently now). Verified: all 8 match at tolerance 2.
- New `tools/Calibrate.ahk` (reads the screen only) and `assets/images/waggle_calibrated.ahk` (loaded last in `waggle_engine.ahk` and `PictureCheck.ahk`): key pictures that no longer match exactly are re-made with the same shape and the colours from the user's game, saved to `assets/images/calibrated/`, and kept only if an independent check agrees (the Pollen label must give the same offset as `WaggleFindPollenBoxTop`). First result: `toppollen` calibrated, now matches at tolerance 2. `-reset` removes all calibrated pictures.
- `assets/images/inventory/waggle_bitmaps.ahk` now holds 55 re-captured item names (every item in the test account's inventory); all match at variation 10 or better where the engine searches.
- Pre-flight in `start()`: the engine no longer starts when the screen offset can't be found or no hive slot is set (it used to warn and carry on); logs "Pre-flight check passed/failed".
- Readable log: `WaggleResetWhy()` names what each `nm_Reset` is for (from the calling function); `DisconnectCheck` logs what was happening when the game was lost and which kind of server it rejoined (worded without "Disconnected" so Discord pings don't double).
- Quest words: `assets/images/calibrated/s16*.png` re-captured from the live quest log by `development/diagnostics/RecaptureQuestWords.ps1` (letter pixels only, rest transparent); `tools/diagnostics/QuestCheck.ahk` reads every objective bar the way the engine does.
- `Calibrate.ahk`: Make Honey / Collect Pollen are calibrated only beside the E key and when the other prompt isn't showing; earlier calibrations count as current.

## 2026-12-14: Honey counter and hourly report
- Honey counter fixed (`services\StatMonitor.ahk`, `core\waggle_engine.ahk`, `core\Macro.ps1`):
  - StatMonitor now starts at every Start, even without Discord. Its hourly report is still sent only when Discord is set up.
  - It writes plain numbers (`WaggleSessionHoney`, `WaggleHoneyPerHour`, `WaggleCurrentHoney`) for the hub. The old values are text like "79.6B".
  - If the first honey reading fails, counting starts from the first good one instead of from 0.
  - The hub's counters are reset to 0 at each Start.
- Hourly report picture restyled: dark navy theme, honey-gold accents, "Waggle Hub · Waggle Engine" line. The original logo and version were removed from the picture.
- Discord bot status in the report: `lib\communication\Discord.ahk` and the report sender record each post's real result in `settings\waggle_bot.ini` (posts, failures, last time, response ms; never the token or URL). The info card shows Online, Problem or No posts yet.
- Hourly report rebuilt in the Waggle Hub style (`services\StatMonitor.ahk`):
  - The hub's colours (Theme.xaml).
  - A header with the hub icon (`assets\icon.png`, with a gold hexagon if the file is missing), the time range and six key-number tiles.
  - Left-aligned section titles with accent bars; the right-hand cards float on the canvas.
  - The text rows of Last hour and This session moved into the tiles.
  - The original info box was replaced by a "Discord bot" card and a "This run" card. The run card keeps the StatMonitor author credit (SP, GPL-3.0).
  - The picture is now 6000x6440.
- Hourly report redesigned from scratch (`services\WaggleReport.ahk`, new). StatMonitor now only collects the numbers and calls `WaggleRenderReport`.
  - The old 6000 px template and its original-style drawing were removed. The picture is 2000x5150 and drawn fresh each hour.
  - Design: navy gradient with a faint honeycomb, rounded gradient panels, and gold, cyan and lavender accents.
  - Sections: honey overview (big numbers with trend chips, plus a smooth honey/sec area chart); activity timeline bar (gather, convert, other); backpack and 12-hour honey area charts; buff heatmap (one cell per minute, average while gathering); nectar bars (striped = from planters); active buffs; one card per planter (growth %, time left); footer with session stats, Discord bot and macro status.
  - Every number from the old report is kept. Planter growth % = (estimated nectar − remaining/864) ÷ estimated nectar, the same formula the old report used for nectar projection.
  - Backup of StatMonitor.ahk before this change: scratchpad only. The old look can be rebuilt from git or the original source if ever needed.

## 2026-12-14: easy Discord setup and accurate reports
- Launcher: new "Connect Discord" card (ui\DiscordConnect.ps1). Make a webhook in Discord, press Copy Webhook URL, press Connect: the launcher picks the link up from the clipboard (only after Connect, 3 minutes at most, Discord webhook links only), checks it with Discord, can rename it "Waggle Hub" with the hub icon, saves it (Use Discord on, webhook mode) and posts a "connected" message. Disconnect clears it. The link is never shown or logged.
- Launcher: "Send test report" button runs StatMonitor.ahk with "test-report": about a minute of live readings, one report titled "Test Report".
- StatMonitor: reports cover the clock hour (a mid-hour test covers the hour so far); activity percentages use the time actually tracked; session time runs to the moment of the report; the first report of a run says so instead of "up/down"; FormatNumber(0) no longer fails; honey readings are retried.

## 2026-12-14: hub start-up
- waggle_engine.ahk: in hub mode (WAGGLE_HUB=1) the hidden engine window no longer focuses its tab control at start-up or on tab changes, so it does not take the keyboard focus from Waggle Hub.

## 2026-12-14: wide report and Waggle-style Discord messages
- WaggleReport.ahk: the hourly report is now a landscape picture (3920 x 2830, two columns: honey, activity, backpack, 12 hours on the left; buff heatmap, nectar, active buffs on the right; planters and session / Discord / macro below), so Discord shows it large instead of as a thin strip. Fixed a case clash (tw / TW) that moved the signature line.
- lib\communication\Discord.ahk: every message gets the Waggle Hub style: bold title with a hexagon mark, details below, Discord's own timestamp (no "[hh:mm:ss]" prefix), footer "Waggle Hub · kind", hub colours (the original colours are mapped). Short one-line messages become the title. Bot replies and pings unchanged.
- Status.ahk: status messages split "State: details" into title and text, with a colour and kind per type (Problem, Boss, Planters, Heads-up, Gathering, Converting, Done, Quests, Engine). "Connected to Discord!" is now "Waggle Engine is online". The honey/pollen picture message uses the same style.
- StatMonitor.ahk: "Session started" and "Hourly report" / "Test report" messages in the same style, with a one-line summary (time window and honey made) under the title.
- StatMonitor.ahk: fixed "test-report never exits". After posting, the reset code read current_backpack, which is only set when a backpack reading arrived that hour; with none (always in a test report, and possible in a real hour) AutoHotkey stopped on an error dialog. Both values now start at 0. Test mode also logs any unexpected error to waggle_bot.ini (LastError) and exits instead of waiting on a dialog. Checked with a copy that posts to a local listener: it now exits with code 0 right after the reply.

- StatMonitor: activity times and the activity bar only count status changes inside the report window (a change stamped later, e.g. after a clock change, gave impossible times like 512409557:18:03).

## 2026-12-14: Discord secrets off the command line
- waggle_engine.ahk starts Status.ahk without the Discord webhook, bot token, night announcement webhook or private server link: those argument positions (3, 4, 32, 33) are now empty strings, so the other arguments keep their numbers. Before, any program that lists processes could read them from Status.ahk's command line.
- Status.ahk reads them itself from settings\wh_config.ini: `[Status] Webhook`, `[Status] BotToken`, `[Status] NightAnnouncementWebhook`, `[Settings] PrivServer`. All other values still come from the command line; changes sent while running (nm_setGlobalStr) work as before. Message text and the Discord send code are unchanged.
- Checked: no other engine script gets a webhook or token on its command line (Heartbeat, background, PlanterTimers, StatMonitor only get flags or the version). Both scripts pass `/validate`. A Status.ahk that was started before this change keeps the old command line until the engine is restarted.
- lib\roblox\Roblox.ahk: the start check ("game screen not readable") failed while standing at the hive. The grey Pollen label at the top is see-through, and over the blue hives it turns bluish (~221,225,243); the label finder rejected pixels more than 20 bluer than red. It now allows a blue tint while red and green stay level. Checked with OffsetCheck.ahk (offset 22, fail 0) and a real start (pre-flight passed, screen offset 22, hive slot 3).

## 2026-12-14: Hive set-up after joining by hand
- Problem: in a server where you have no hive yet (you joined yourself, so the macro never claimed one), it walked to the Hive slot number (3), which belonged to another player, and treated that hive as yours. It then "converted" there until Inactive Honey, every round.
- Cause: the colour fallback in atHive() (WaggleHiveBanner, blue banner with white text) also matches other players' prompts, e.g. "Send Trade Request to <name>" when you stand next to someone at their hive.
- New lib\vision\WaggleOcr.ahk: reads the words in a small screen area with the text recognition built into Windows (based on StatMonitor's ocr(), GPL-3.0). It never shows a dialog or exits; on any problem it returns no text. WaggleBannerIsMine() accepts the banner only if it says Honey/Pollen and not Trade/Request/Claim. Tested: "Send Trade Request to ..." -> not yours; "To Make Honey, Collect Pollen" -> yours; about 50 ms per read, 32- and 64-bit.
- waggle_engine.ahk: atHive() uses that word check for the colour fallback. After the walk to the Hive slot, if it is not your hive, the macro now claims a free hive once (the original nm_claimHiveSlot, which also saves the new slot number). If that fails it stops with a message saying to set the right Hive slot on the Movement page, instead of using someone else's hive.
- lib\roblox\Roblox.ahk: the Pollen label finder now counts any light pixel close to grey (lowest channel > 175, spread <= 40) instead of allowing only a blue tint. Over a cyan name plate the label reads ~220,242,242 and the start check failed again. OffsetCheck: offset 22, fail 0.
- Checked live: pre-flight passed, "No hive of yours at slot 3", claim attempts, "Claimed: Hive Slot 5" (your bees and the "To Make Honey" banner at slot 5), then Traveling and Gathering at Pine Tree.
- Not a change: a short-lived edit that widened the Inactive Honey check was undone. The yellow it found was the honey number itself, so it would always have said honey was rising.
- Overnight change (2026-12-15): if no hive of yours is found at the Hive slot and none can be claimed, the macro no longer stops. It closes Roblox and joins another server, where the reconnect code (nm_claimHiveSlot) claims a hive. The reset-loop guard still stops it after 20 failed resets.

- Night-run fixes (hive not found after walk back / reset):
  - Reset loop restarts Roblox after 4 failed resets in a row instead of 9 (overnight a restart fixed it every time; 9 resets cost about 3 minutes).
  - "Stuck: bag unchanged for 4 min" twice in a row restarts Roblox at the next reset (its own counter, because the honey check clears the frozen-game counter while gathering) (overnight 7 stuck gathers in a row wasted 50 minutes).
  - When the hive can't be found (walk back, reset, walk from spawn) or gathering is stuck, a half-size picture of the game is saved to settings\debug_shots (newest 30 kept) so the cause can be seen.
  - Backup of the script before this change: core\waggle_engine.ahk.before-hivefix-*.bak
- Convert after a reset: the Make Honey (E) button is looked for for up to 5 s instead of once. Before, when it had not appeared yet, the full backpack was taken straight back to the field unconverted (2 of 4 trips in the 2026-12-15 test run). If it still is not there with pollen in the bag, the macro resets once more and converts (status "Failed: Convert ...", picture "noconvert" in settings\debug_shots).
- Walk back to the hive: always uses the original walking-only route (nm_walkFrom passes MoveMethod "Walk" to the path). Pine Tree was the only field whose return could take the cannon + glider route, which ignores the hive slot and missed the hive 2 times out of 4 in the 2026-12-15 test. Waggle's 91 path files were checked against the original v1.1.2 and its latest code on GitHub: all identical. Trips out to the fields still use the cannon.
  - Note: the 2026-12-15 17:37 test ran with Roblox on a 1080x1920 portrait screen (the landscape monitor had disconnected), so it does not show whether this route is better; 2 of 3 walk backs missed there. A reset right after a miss showed the backpack at 0 pollen.
- 2026-12-15: Roblox on a tall screen. When the main monitor turns off, Windows moves Roblox to a portrait monitor, where the walk back missed the hive 11 of 14 times. `WaggleWideScreen()` moves Roblox back onto a wide monitor if one is connected (tested: back to 1920x1080 in about 2 s); if none is, the engine waits (status "Waiting") before going out to gather and before the walk back, keeping the bag, and continues when the game is wide again. The pre-flight check refuses to start on a tall screen.
- 2026-12-16: hive search in both directions. Recorded walk backs showed the walk stopping one hive past the hive (to its left), after which `nm_findHiveSlot` walked left, away from it, to the end of the row. When the left search finds nothing, it now walks right for up to 20 s checking each pad.
- 2026-12-16: the walk back always ends at the ramp. For hive slot 3 the original engine stops straight in front of pad 3 with nothing to line up against, and the recordings showed that stop drifting left by a hive or more. `nm_walkFrom` now gives the route slot 0, so it ends the way the original ends it for every other slot: walk right to the ramp, then search left. The path files are unchanged.
- 2026-12-16: ramp ending taken out again (the 17:01 recording showed slot 3's own ending reaching the hive and the ramp ending walking past it). Before the second (rightward) hive search, the character now walks into the hive fronts and steps back 2 tiles, because the recording showed the search passing the hive too far back for the Make Honey prompt to show.

## Own watchdog, old timers window removed (2026-12-19)
- `core\Heartbeat.ahk` was written new for Waggle Hub (no inherited code; same messages to the engine). A sleeping PC no longer looks like a frozen engine; Roblox is only closed when Roblox is the problem or the first restart did not help (so a restart keeps your server and hive); a restart counts only when the new engine answers; after giving up it stays stopped until you start again; log lines retry when the hub is reading the log. Tested with a stand-in engine: 16 checks, twice.
- `tools\PlanterTimers.ahk` (the old planter timer window) was removed: the hub's Tasks page shows planter timers, and the old window could only be opened from the engine's hidden window.
- `core\background.ahk` was written new for Waggle Hub (same messages to the engine, the backpack text reader kept). No screen checks without a visible Roblox window (before, it searched the desktop); each check runs on its own, so one failing never stops the rest; an unreadable backpack keeps the last good number instead of reporting 0 %, with a new colour formula as the backup; night needs five steady seconds and is cleared by any day picture; only the settings it uses are taken from setting messages (the webhook is never loaded into it); a reconnect interval of 0 no longer errors. Tested against a stand-in engine: reconnect, heartbeat, balloon reminder, no repeats, no false death or night, interval 0 (8 checks). The screen checks themselves still need a run with the game visible.
- `services\StatMonitor.ahk` was written new for Waggle Hub (same messages and the same report picture). The buff reader is its own file, `services\WaggleBuffs.ahk`, table-driven, and gave the same answers as the old one on 254 saved buff strips. The honey reader is about 6x faster (0.4 s against 2.4 s) and on 19 saved game pictures made no wrong reads (the old one read 224,976,798,809 as 8,809 once); a single jump of more than 8x is only taken when it lasts three minutes. The hourly counts now reset every hour even with Discord off (before, they kept adding up). A test run (`WAGGLE_TEST_URL`) posts to a local address instead of Discord and doesn't bring Roblox to the front.
- `services\Status.ahk` was written new for Waggle Hub (same arguments, messages and Discord commands). The commands live in one table that also builds `?help`; the settings `?set` may change, and the timers, moved to `data\discord_settings.txt` and `data\discord_timers.txt` (setting numbers now come from `lib\data\enum`, so they can't drift), and the pictures to `assets\images\status\bitmaps.ahk`. Fixed on the way: `?get webhook` (or bot token, night webhook, private link) no longer posts the secret, `?upload` refuses the settings file or any file holding the webhook or token, `?shrine` no longer crashes, `?finditem` no longer searches after saying the name is not valid, `?debug` gives the player's clipboard back and points to the Waggle Hub Discord, the debug log is trimmed again past 8 MB (the trim never ran), the live honey message no longer breaks when Roblox is hidden and is edited every 3 s (was every 1 s, near Discord's limit), blender colours above #FFFFFF show, the "online" message is only sent with Discord on, and the report channel post no longer keeps StatMonitor waiting. The old `settings\personal_commands.ahk` hook was dropped. A test run (`WAGGLE_TEST_DIR`, `WAGGLE_TEST_URL`) posts to a local address and presses no keys, clicks nothing and closes nothing.
- Rechecked all four rewritten files against the old ones. Two more fixes: StatMonitor keeps an activity or backpack message that arrives in the first seconds of a new hour (before, it was dropped until the next change, as in the old file), and Status posts the `?finditem` picture after answering the engine, so the engine is no longer held up while Discord is slow.
- Live test (2026-12-19 evening, hive 2): two fixes. The start check couldn't find the Pollen label box in front of a yellow hive (the see-through box turns cream, ~247,233,204), so the colour spread allowed in `WaggleFindPollenBoxTop` went from 40 to 55 (offset 22, as before). The new background reader kept the last bag reading forever when neither the numbers nor the bar colour could be read; an empty bar has no colour, so a stale 29% caused a false "no Make Honey button" reset. It now gives 0% after the 10-second hold, like the old reader.

## Engine tidy-up (2026-12-20)
- `WaggleTellHelpers()` in `core\waggle_engine.ahk` sends the macro state (message 0x5552, item 23) to Status, Heartbeat and background. It replaces three copied blocks in start, pause and resume, and Stop now sends "stopped" before the engine reloads, so the watchdog never takes a stop for a hang.
- `Background()` (every 2 seconds) only keeps the stats current while the macro is stopped: no boost, hotbar or bug-death check can apply then. `nm_setStats()` redraws the stats text only when it changed.
- `lib\utilities\WaggleShared.ahk`: `UnixNow`, `IntNames` and `StrNames`, which background, Status and StatMonitor each had a copy of.
