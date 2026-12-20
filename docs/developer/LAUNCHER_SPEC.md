# Waggle Hub launcher: layout and settings

The launcher is the one window you use for Waggle Hub. It starts, pauses and stops the macro, edits all its settings and shows what it's doing. The macro runs on this PC (Roblox does not run inside a virtual machine, so there is no VM mode).

Settings are saved in the macro's own files (`settings\wh_config.ini`), so the launcher and the macro never disagree. The **INI key** column shows where each setting is stored.

---

## 1. Window layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ ◉ Waggle Hub v0.5 BETA                                           ─  □  ✕   │  title bar (36 px)
├──────────────┬───────────────────────────────────────────────────────────────┤
│ OVERVIEW     │  [lock banner, only on settings pages while the macro runs]   │
│  Home        │                                                               │
│ AUTOMATION   │                                                               │
│  Gather      │            PAGE CONTENT (changes with the sidebar)            │
│  Tasks       │                                                               │
│  Boost       │                                                               │
│  Quests      │                                                               │
│  Movement    │                                                               │
│ SYSTEM       │                                                               │
│  Tools       │                                                               │
│  Discord     │                                                               │
│  Settings    │                                                               │
│  About       │                                                               │
│ [▶ Start  F1]│                                                               │
│ [❚❚ Pause F2]│                                                               │
│ [■ Stop   F3]│                                                               │
├──────────────┴───────────────────────────────────────────────────────────────┤
│ ● Running · Gathering   Runtime 1:24:05   Honey/hr 41.2M   3:12 left  ● Roblox open │  status bar (26 px)
└──────────────────────────────────────────────────────────────────────────────┘
```

- **Size:** 1180 × 760, resizable (minimum 980 × 640). Remembers its position. Two-column pages stack into one column below about 760 px of content width; long pages scroll.
- **Sidebar (180 px):** 10 pages in three groups. The selected page has a darker purple row and a 3 px gold bar. Start, Pause and Stop are always visible at the bottom.
- **Start / Pause / Stop:** Start is the gold main action. While the macro runs it reads "Running" and pulses slowly; Pause becomes available and turns into Resume while paused; Stop is always there. F1/F2/F3 still work everywhere.
- **Status bar:** state and current task, runtime, honey per hour, time left in the field (only when there is one), and Roblox open / minimised / closed.
- **Locked while running:** settings pages show the banner "Settings are locked while the macro is running. Stop the macro to make changes." Their controls are disabled one by one, so the page stays readable. Home, Tools and About stay usable. (The engine reads its settings only when it starts, so stopping really is required.)
- **Planters** is no longer its own page: it is the second tab of **Tasks**.

## 2. Look (theme)

All colours, text styles and control templates are in `hub\Themes\Theme.xaml`. Pages use these resources only.

| Element | Value |
|---|---|
| Surfaces | window `#14121B`, sidebar `#191621`, cards `#211D2B`, raised `#2A2436`, inputs `#18151F`, hover `#30293C`, selected `#352849` |
| Borders | cards `#383143`; control edges `#81728F` (3:1 against the surfaces); selected chips and segments `#8154C8` |
| Text | primary `#F4F1F8`, secondary `#B9B0C7`, muted `#A398B2`; text on a selected chip `#E5D5FF` |
| Accents | honey gold `#F5B93B` (hover `#FFD477`, pressed `#DDA12D`) only for Start, main buttons, the sidebar bar, tab bars and important progress; purple `#A477E8` for switches, sliders, focus and selected chips |
| States | success `#60D394`, warning `#F5B93B`, error `#F07885`; ready/stopped shows a muted purple dot. A dot always has a word next to it |
| Type | Segoe UI: page title 26 SemiBold, section 16, setting labels 14, inputs 13, help text 12, sidebar 13, status bar 12, big numbers 28 |
| Spacing | 4 / 8 / 12 / 16 / 20 / 24 / 32 px; page padding 24, card padding 16, space between cards 16, sidebar rows 36 px, inputs 32 px, buttons 34–36 px |
| Shapes | buttons and inputs 6 px, cards 8 px, chips 12 px, switches fully round; no gradients, no card shadows |
| Icons | Segoe Fluent Icons (Segoe MDL2 Assets fallback), 16 px in the sidebar |
| Window | 1180 × 760 by default, 980 × 640 at least; no scaling of the whole window (it follows Windows' DPI) |

### Motion

| What | How |
|---|---|
| Sidebar | one gold bar slides to the selected row, 180 ms ease-in-out; the row background fades in |
| Page change | fade 0.65 → 1 and 6 px rise, 160 ms ease-out; the first visit to a page brings its cards in one after another (25 ms apart, 250 ms at most) |
| Tabs and segments | a bar (tabs) or pill (segments) slides to the choice, 160–180 ms |
| Buttons | hover 100 ms; press scales to 0.97 in 70 ms, back in 120 ms; nothing moves when disabled |
| Switch | knob slides and colours change in 150 ms |
| Expanders | body fades in with a 4 px rise, 160 ms |
| Progress bars | glide from where they are to the new value, 150 ms |
| Home numbers | count up to the new value in at most 200 ms, only when they change |
| Running | the status dot pulses every 1.8 s, the Start button icon every 2.4 s; both stop when the run ends or the window is minimised |
| Toasts | bottom right, at most 3; in with a 12 px rise in 200 ms, out in 140 ms; done messages close after 3 s, warnings after 6 s, errors stay until closed |
| Lock banner | fades, 150 ms |
| Live game view | fades in once, 120 ms, when the picture first appears |

**Motion** (Settings → General, saved in `launcher.ini` as `Motion`): **Full** (everything above), **Reduced** (short fades only; used automatically while the macro runs) or **Off** (nothing moves). If it was never set, the hub follows Windows' "Show animations" setting (and the old `ReduceMotion=1` counts as Reduced). Switching to or from Off changes hover and switch effects after the hub is reopened.
## 3. Pages

### 3.1 Home

| Area | What it shows or does |
|---|---|
| **Status card** (large) | State (Running / Paused / Stopped / Error), current task ("Gathering Pine Tree"), field, pattern, time in task, bag fill % |
| **Big buttons** | ▶ Start (F1), ❚❚ Pause (F2), ■ Stop (F3). |
| **Session stats** | Honey this session, honey/hour, gather time, convert time, quests done, bugs and bosses killed, planters collected, disconnects |
| **Live view** | A small preview of the Roblox window, even when other windows cover it. Updates every 2 seconds. |
| **Activity log** | The last 50 lines of the macro's log, newest first, colour-coded (resets red, travel blue, gathering green) |
| **Pre-flight check** | Before Start: Roblox found · screen readable · English · hive slot set · nothing covering the game. A red ✕ with a "Fix" hint on each problem. |
| **Warnings** | Banner messages such as "Reset loop stopped: screen not readable" or "Walk-back route clock switched off after 3 failures" |

### 3.2 Gather (up to 3 fields, one tab each)

| Setting | Control | Options | INI key (`[Gather]`) |
|---|---|---|---|
| Field | dropdown | Sunflower, Dandelion, Mushroom, Blue Flower, Clover, Spider, Strawberry, Bamboo, Pineapple, Stump, Cactus, Pumpkin, Pine Tree, Rose, Mountain Top, Coconut, Pepper (fields 2–3 also: None) | FieldName1–3 |
| Pattern | dropdown | Auryn, CornerXSnake, Diamonds, e_lol, Fork, Lines, Slimline, Snake, Squares, Stationary, SuperCat, XSnake | FieldPattern1–3 |
| Pattern size | segmented | XS, S, M, L, XL | FieldPatternSize1–3 |
| Pattern width (repeats) | number 1–9 | | FieldPatternReps1–3 |
| Invert front/back | toggle | | FieldPatternInvertFB1–3 |
| Invert left/right | toggle | | FieldPatternInvertLR1–3 |
| Shift-lock while gathering | toggle | | FieldPatternShift1–3 |
| Drift compensation | toggle | | FieldDriftCheck1–3 |
| Rotate camera | dropdown and number | None, Left, Right × 1–4 | FieldRotateDirection1–3, FieldRotateTimes1–3 |
| Gather until (minutes) | number 1–999 | | FieldUntilMins1–3 |
| Gather until (bag %) | slider 0–100 | | FieldUntilPack1–3 |
| Return to hive by | segmented | Walk, Reset | FieldReturnType1–3 |
| Sprinkler spot | 3×3 grid picker | Center, Upper Left, Upper, Upper Right, Right, Lower Right, Lower, Lower Left, Left | FieldSprinklerLoc1–3 |
| Sprinkler distance | number 1–10 | | FieldSprinklerDist1–3 |
| **Use recommended setup** (Waggle) | button | Loads the tuned defaults for the chosen field (for example Pine Tree → CornerXSnake M, width 3, left ×2, Upper Left 7) | — |
| **Field preview** (Waggle) | picture | A top-down sketch of the field with the pattern and sprinkler spot drawn on it | — |

### 3.3 Tasks (collect and kill)

Each item is a card with an on/off toggle and the time since it last ran (read from `Last…` keys).

| Group | Items | INI keys (`[Collect]`) |
|---|---|---|
| **Dispensers** | Wealth Clock, Honey, Royal Jelly, Blueberry, Strawberry, Coconut, Glue, Treat | ClockCheck, HoneyDisCheck, RoyalJellyDisCheck, BlueberryDisCheck, StrawberryDisCheck, CoconutDisCheck, GlueDisCheck, TreatDisCheck |
| **Machines** | Ant Pass (Pass / Challenge), Robo Pass, Sticker Printer (egg choice), Honeystorm, Samovar, Snow Machine, Lid Art, Gummy Beacon, Candles, Feast, Gingerbread, Stockings, Wreath | AntPassCheck/AntPassAction, RoboPassCheck, StickerPrinterCheck/Egg, HoneystormCheck, … |
| **Memory Match** | Normal, Mega, Night, Extreme, Winter, plus items to ignore | NormalMemoryMatchCheck … , *MatchIgnore |
| **Bug runs** | Ladybugs, Rhino Beetles, Spider, Mantis, Scorpions, Werewolf (each: kill, collect loot), interrupt gathering | Bugrun…Check, Bugrun…Loot, BugrunInterruptCheck |
| **Bosses** | King Beetle (amulet: keep/replace), Tunnel Bear, Stump Snail (health), Commando Chick (health), Coconut Crab | KingBeetleCheck, TunnelBearCheck, StumpSnailCheck, CommandoCheck, CocoCrabCheck, … |
| **Mondo Chick** | on/off, action (Buff / Kill), seconds, loot direction (Left / Right / Random / Ignore) | MondoBuffCheck, MondoAction, MondoSecs, MondoLootDirection |
| **Vicious Bee** | Stinger hunt on/off, fields to check (Clover, Spider, Cactus, Rose, Mountain Top, Pepper), daily bonus | StingerCheck, Stinger…Check |
| **Blender and Shrine** | Up to 3 items with amounts and repeat counts | `[Blender]`, `[Shrine]` |

### 3.4 Boost

| Setting | Control | INI key (`[Boost]`) |
|---|---|---|
| Field boosters (Blue, Red, Mountain), in order | 3 dropdowns | FieldBooster1–3 |
| Minutes between boosters | number | FieldBoosterMins |
| Booster stacks | number | FieldBoostStacks |
| Boost chaser (go to boosted field) | toggle | BoostChaserCheck |
| Per-field "follow this boost" | 17 toggles | …BoosterCheck |
| Auto field boost: dice, glitter, slot and limits | toggles, numbers | AFB… |
| Hotbar slots 2–7: when to use, every N seconds, max uses | dropdown (Never, Always, At Hive, Gathering, Attacking, Microconverter, Whirligig, Enzymes, GatherStart, Snowflake) and numbers | HotbarWhile2–7, HotbarTime2–7, HotbarMax2–7 |
| Sticker stack: on/off, item (Tickets / Sticker / Sticker+Tickets), hive and cub skins, timer | toggles, dropdown | StickerStack… |

### 3.5 Quests

| Setting | Control | INI key (`[Quests]`) |
|---|---|---|
| Polar Bear, Honey Bee, Black Bear, Brown Bear, Bucko Bee, Riley Bee quests | 6 toggles | …QuestCheck |
| Let quests interrupt gathering (Polar, Bucko, Riley) | toggles | …GatherInterruptCheck |
| Gather minutes for quest fields | number | QuestGatherMins |
| Return from quest field by | Walk, Reset | QuestGatherReturnBy |
| Use quest field boosts | toggle | QuestBoostCheck |
| **Progress view** | read-only list of the current quest's tasks and progress | …QuestProgress |

### 3.6 Planters (the Planters tab of Tasks)

| Setting | Control | INI key (`[Planters]`) |
|---|---|---|
| Mode | segmented: Off, Manual, Automatic (+) | PlanterMode 0/1/2 |
| Max planters | number 1–3 | MaxAllowedPlanters |
| **Automatic:** nectar priorities (5) with minimum % | drag-to-sort list with % sliders | n1–n5priority, n1–n5minPercent |
| **Automatic:** allowed planters | 12 toggles: Plastic, Candy, Blue Clay, Red Clay, Tacky, Pesticide, Heat-Treated, Hydroponic, Petal, Planter of Plenty, Paper, Ticket | …PlanterCheck |
| **Automatic:** allowed fields | 17 toggles | …FieldCheck |
| **Manual:** 3 slots × cycle of planter, field, glitter, harvest when full | table | MPlanter…, PlanterManualCycle1–3 |
| Harvest every N hours or when full | number, toggle | HarvestInterval, HarvestFullGrown, AutomaticHarvestInterval |
| Gather in planter field, collect loot, convert full bag | toggles | GotoPlanterField, GatherPlanterLoot, ConvertFullBagHarvest |
| **Timers** | live countdown per planter, with nectar % estimate | PlanterHarvestTime1–3, PlanterEstPercent1–3 |

### 3.7 Movement (Waggle)

| Setting | Control | INI key |
|---|---|---|
| Hive slot | 1–6 picker, with a picture of the 6 hives. **Detect** button (planned) | `[Settings]` HiveSlot |
| Movement speed | number, with **Detect** button (planned) and a warning when a speed buff is active | `[Settings]` MoveSpeedNum |
| Travel method | segmented: Walk, Cannon | `[Settings]` MoveMethod |
| Sprinkler | dropdown: None, Basic, Silver, Golden, Diamond, Supreme | `[Settings]` SprinklerType |
| Hive bees | number 1–50 | `[Settings]` HiveBees |
| Convert balloon | dropdown: Never, Every N minutes, Always, Gather; plus minutes | `[Settings]` ConvertBalloon, ConvertMins |
| **Walk back instead of reset** (Waggle) | toggle | `[Settings]` WalkBackFromTasks |
| **Walk-back routes** (Waggle) | table: route, successes, failures, status (on / switched off), a "Turn back on" button | `settings\walkback_stats.ini` |
| **Path Recorder** (Waggle) | button that opens the recorder | — |
| **Path tester** | pick a "go to" and a "walk back" path, number of runs, Run | — |
| Key delay | number (ms) | `[Settings]` KeyDelay |
| Task order | drag-to-sort list: Night, Mondo, Planter, Bugrun, Collect, QuestRotate, Boost, GoGather | `[Settings]` priorityListNumeric |

### 3.8 Tools

Usable while the macro runs. Its own switches save straight to `launcher.ini` (no Apply).

| Area | What it does | Stored in `launcher.ini` |
|---|---|---|
| **Open with Windows** | Adds or removes a "Waggle Hub" shortcut in the Windows Startup folder (opens the hub with `-AutoStart`). The hub repoints it if its folder moves. | StartWithWindows |
| **Also press Start** | When opened with Windows, press Start once the engine has loaded | AutoStartMacro |
| **Watchdog** | If the engine closes by itself while the macro runs, start it again and press Start. Never after a Stop ("End: Macro" in the log). At most 3 restarts an hour. On by default. | Watchdog |
| **Stop the macro** | Never, or after 1–24 hours of running | StopAfterHours |
| **Path Recorder** | Opens `tools\PathRecorder.ahk` | — |

The engine's own window is never shown by the hub.

### 3.9 Discord (notifications and remote control)

| Setting | Control | INI key (`[Status]`) |
|---|---|---|
| Enable Discord | toggle | DiscordCheck |
| Mode | Webhook, Bot | DiscordMode |
| Webhook URL / bot token | password box with "show" toggle | Webhook, BotToken |
| Your Discord user ID (for pings) | text | discordUID |
| Main and report channel IDs | text | MainChannelID, ReportChannelID |
| Screenshots on: honey, death, balloon, Vicious Bee, planters, amulets, machines, critical errors | toggles | …SSCheck |
| Pings on: disconnect, game frozen, unexpected death, emergency balloon, critical error | toggles | …PingCheck |
| Bot command prefix | text | commandPrefix |
| **Send test message** | button | — |

### 3.10 Settings

| Setting | Control | INI key (`[Settings]`) |
|---|---|---|
| Hotkeys: Start, Pause, Stop, Timers, Auto-clicker, Debug | key pickers (defaults F1, F2, F3) | StartHotkey, PauseHotkey, StopHotkey, … |
| Reconnect: private server link, fallback servers 1–3, public fallback, method (Deeplink / Browser), daily reconnect time or interval | text, toggles, numbers | PrivServer, FallbackServer1–3, PublicFallback, ReconnectMethod, ReconnectHour/Min/Interval |
| Claim method | Deeplink, Browser | ClaimMethod |
| Always on top, window transparency | toggle, slider | AlwaysOnTop, GuiTransparency |
| Hide errors, ignore wrong Roblox settings | toggles | HideErrors, IgnoreIncorrectRobloxSettings |
| Debug log | toggle, plus "Open log folder" | `[Status]` DebugLogEnabled |
| Release channel | Stable, Beta | ReleaseChannel |
| Auto-clicker: clicks, delay, duration, infinite | numbers, toggle | ClickCount, ClickDelay, ClickDuration, ClickMode |
| **Back up / restore settings** (Waggle) | buttons that save and load a .zip of the settings folder | — |
| **Presets** (Waggle, planned) | "Pine Tree best", "Quest grinding", "Overnight AFK": one click to load | — |

### 3.11 About

- Version, plus a "Check for updates" button.
- "Waggle Hub's engine started from an earlier GPL-3.0 macro" (credits in THIRD_PARTY_NOTICES.md). Links to the license and to the source code.
- Lists of what's changed (WAGGLE_CHANGES.md) and the roadmap (ROADMAP.md).

---

## 4. How the launcher controls the macro

| Action | How |
|---|---|
| Open the engine | Starts `engine\runtime\AutoHotkey32.exe engine\core\waggle_engine.ahk` with `WAGGLE_HUB=1`, so its window stays hidden. Done when the hub opens. |
| Start / Pause / Stop | Window message `0x5550` with 1 / 2 / 3 to the engine's script window: the same message the engine's Discord remote uses. No key presses, so nothing goes to the wrong window. |
| Read status | Last lines of `settings\debug_log.txt`, plus `[Status]` values in wh_config.ini |
| Save settings | Written straight to `wh_config.ini`, then the engine is restarted so it uses them. Never while the macro is running. |

## 5. Files

| File | Purpose |
|---|---|
| `WaggleHub\Waggle Hub.exe` | Starts the hub program below, with no console window |
| `WaggleHub\app\WaggleHub.Hub.exe` | The hub (C# + WPF on .NET Framework 4.8, part of Windows; nothing to install). Source in `hub\` |
| `WaggleHub\launcher.ini` | The launcher's own settings: window position, last page, Tools page options |
| `WaggleHub\automation\` | The launcher's log |
