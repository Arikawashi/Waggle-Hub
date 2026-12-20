# Waggle Hub user guide

Waggle Hub is a macro app for **Bee Swarm Simulator** on Roblox, for Windows. You pick your field and settings,
press **Start**, and it gathers, converts and recovers by itself. The macro engine runs hidden behind the window.

## What you need

- Windows 10 or 11. Everything else Waggle Hub needs is included (.NET Framework 4.8 is part of Windows).
- The Roblox desktop app, with Bee Swarm Simulator.
- A wide screen; 1920 × 1080 works best. Keep the Roblox window fully visible and the game language set to English.

## Install

1. Download `Waggle-Hub-<version>.zip` from the GitHub **Releases** page.
2. Check the download (optional): the `.sha256` file next to it holds its SHA-256 checksum. In PowerShell:
   `Get-FileHash Waggle-Hub-<version>.zip` should print the same value.
3. Extract the zip to a normal folder you own, for example `Documents\Waggle Hub`.
   Don't run it from inside the zip, and don't put it in `Program Files`.
4. Open **`Waggle Hub.exe`**.

### "Windows protected your PC"

Waggle Hub isn't signed with a paid code-signing certificate, so Windows SmartScreen may warn you the first time.
Click **More info**, then **Run anyway**. The full source code is on GitHub and in the source zip of every release.

## First start

1. Open Roblox and join Bee Swarm Simulator.
2. Open Waggle Hub. The **First-time setup** card at the top of Home walks you through:
   - your **hive slot** (slot 1 is next to the red cannon);
   - your **movement speed**: press **Read** to read it from the game, then **Use**;
   - the keys the macro presses (keep Roblox's default keys);
   - Roblox's own settings (it checks them for you) and the English language.
3. Press **Save** at the bottom of the window to keep the settings, then **Done** on the card.
4. Pick your field on the **Gather** page, or apply a preset there or on Home: **Pine Tree — Recommended** is a
   good place to start. Save your own setups in the three **custom preset slots**. Applying a preset only fills
   unsaved changes: press **Save** to keep them.
5. Optional: on the **Discord** page, press **Connect Discord** to get status messages and reports in your channel.
6. Press **Start** (or **F1**). **F2** pauses, **F3** stops.

To run while you're away, leave the PC on and don't lock the screen (Win+L) or sign out: the macro can't see or
control a locked screen. On the **Tools** page you can have Waggle Hub open with Windows and press Start by itself.

## Your data stays on your PC

Your settings, Discord details, logs and pictures stay in the Waggle Hub folder (`launcher.ini`,
`engine\settings\`, `automation\`). Waggle Hub creates them with default values on the first start; none of them
are in the download. Waggle Hub never sends anything anywhere except the Discord messages you set up yourself.

## Updating

Download the new zip and extract it over your Waggle Hub folder (close Waggle Hub first). Your settings are kept,
because they are not in the zip. Releases are announced on the Waggle Hub Discord server and on GitHub.

## Common problems

- **"Not ready" on Home:** the pre-flight check below it names what's wrong and how to fix it.
- **It walks past the hive:** check the hive slot and the movement speed (read it again with no speed buffs).
- **Nothing happens in the game:** make sure Roblox is visible, not minimised, and on a wide screen.
- **A route gets stuck somewhere:** try it on its own with **Tools → Path tester**.

## Reporting a bug

Use **About → Report a bug** (GitHub issues). Say what you did and what happened, and attach
`automation\launcher.log` and `engine\settings\debug_log.txt`. They hold no passwords or webhooks, but
look them over before sharing.
