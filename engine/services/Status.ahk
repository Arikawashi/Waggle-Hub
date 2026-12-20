; Waggle Hub: sends the engine's status lines to Discord and runs the Discord commands.
; Copyright (C) Waggle Hub contributors. Licensed under the GNU GPL v3 (see engine\LICENSE.md).
;
; The engine starts it with 37 arguments in fixed places (see ArgNames). Places 3, 4, 32 and 33 stay empty: the
; webhook, bot token, night webhook and private server link are read from settings\wh_config.ini instead, because
; any program can read another program's command line.
;
; Messages it answers
;   0xC2    a status line from the engine: "[MM/DD][hh:mm:ss] State: details"
;   0x4A    WM_COPYDATA from StatMonitor: a JSON message for the report channel
;   0x5552  a number setting changed: wParam = its place in lib\data\enum\EnumInt.ahk, lParam = the value
;   0x5553  a text setting changed: wParam = its place in EnumStr.ahk, lParam = its section's number; read from the file
;   0x5556  the watchdog asks whether this script is alive; answered with 0x5556, 3
;   0x5559  the engine's answer to ?finditem: wParam = the item's row on screen, or 0 with the reason in lParam
;
; Test run: WAGGLE_TEST_DIR names a folder with its own settings\wh_config.ini (and commands.txt, whose new lines are
; run as Discord commands); WAGGLE_TEST_URL receives every post. A test run never touches Discord, your settings,
; your keyboard, mouse, windows or screen, and talks to WgTestEngine.ahk instead of the engine.

#Requires AutoHotkey v2.0
#NoTrayIcon
#SingleInstance Force
#MaxThreads 255
#Warn VarUnset, Off

#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "data\JSON.ahk"
#Include "communication\Discord.ahk"
#Include "roblox\Roblox.ahk"
#Include "utilities\ErrorHandling.ahk"
#Include "utilities\WaggleShared.ahk"   ; UnixNow, IntNames, StrNames

TESTDIR := EnvGet("WAGGLE_TEST_DIR"), TESTURL := EnvGet("WAGGLE_TEST_URL")
TESTING := (TESTDIR != "")
SetWorkingDir TESTING ? TESTDIR : A_ScriptDir "\.."
CoordMode "Mouse", "Client"
if TESTING
	OnError(TestError, -1)
else if (A_Args.Length = 0) {
	MsgBox "Waggle Hub starts this script. It is not meant to be opened by itself.", "Waggle Hub"
	ExitApp
}

CONFIG := "settings\wh_config.ini"
ENGINE := TESTING ? "WgTestEngine.ahk ahk_class AutoHotkey" : "waggle_engine ahk_class AutoHotkey"
HELPER := TESTING ? "WgTestHelper.ahk ahk_class AutoHotkey" : "background.ahk ahk_class AutoHotkey"
WATCHDOG := TESTING ? "WgTestDriver.ahk ahk_class AutoHotkey" : "Heartbeat.ahk ahk_class AutoHotkey"
COLOUR_INFO := 10778600, COLOUR_BAD := 15759493, COLOUR_GOOD := 6345620, COLOUR_DARK := 2829617
OURDISCORD := "https://discord.gg/QcXrSQuEqB"

; ---- settings: the whole settings file, then the engine's arguments on top
(S := Map()).CaseSense := 0, S.Default := ""
try
	for section in StrSplit(IniRead(CONFIG), "`n", "`r")
		Loop Parse IniRead(CONFIG, section), "`n", "`r"
			if (p := InStr(A_LoopField, "="))
				S[SubStr(A_LoopField, 1, p - 1)] := SubStr(A_LoopField, p + 1)
ArgNames := ["discordMode", "discordCheck", "", "", "MainChannelCheck", "MainChannelID", "ReportChannelCheck", "ReportChannelID"
	, "WebhookEasterEgg", "ssCheck", "ssDebugging", "CriticalSSCheck", "AmuletSSCheck", "MachineSSCheck", "BalloonSSCheck", "ViciousSSCheck"
	, "DeathSSCheck", "PlanterSSCheck", "HoneySSCheck", "criticalCheck", "discordUID", "CriticalErrorPingCheck", "DisconnectPingCheck"
	, "GameFrozenPingCheck", "PhantomPingCheck", "UnexpectedDeathPingCheck", "EmergencyBalloonPingCheck", "commandPrefix"
	, "NightAnnouncementCheck", "NightAnnouncementName", "NightAnnouncementPingID", "", "", "DebugLogEnabled", "MonsterRespawnTime"
	, "HoneyUpdateSSCheck", "discordUIDCommands"]
for i, name in ArgNames
	if (name != "" && i <= A_Args.Length)
		S[name] := A_Args[i]
if (S["MacroState"] = "")
	S["MacroState"] := 0

; setting numbers shared with the engine and background.ahk
INTS := IntNames(), STRS := StrNames()
SECTIONS := ["Boost", "Collect", "Gather", "Planters", "Quests", "Settings", "Status", "Blender", "Shrine"]
INTNUM := Places(INTS), STRNUM := Places(STRS), SECTNUM := Places(SECTIONS)

; the Discord helper reads these as globals
webhook := bottoken := MainChannelID := "", discordMode := MainChannelCheck := 0, commandPrefix := "?", command_buffer := []
LibSettings()

pToken := Gdip_Startup()
(StatusPictures := Map()).CaseSense := 0
#Include "%A_ScriptDir%\..\assets\images\status\bitmaps.ahk"
(hBitmapsSBT := Map()).CaseSense := 0
#Include "%A_ScriptDir%\..\assets\images\gui\blendershrine_bitmaps.ahk"
#Include "%A_ScriptDir%\..\lib\data\memorymatch.ahk"

RULES := LoadRules(), TIMERS := LoadTimers(), BLENDER := BlenderItems()
COMMANDS := [
	; names, what runs it, how to type it, what it does, list (1 = ?help, 2 = ?help advanced)
	["help", CmdHelp, "help", "This list (also ``help advanced``, ``help set``, ``help priority``)", 1],
	["screenshot ss", CmdScreenshot, "screenshot", "A picture of the screen (``ss mode all|window|screen``)", 1],
	["start", CmdStart, "start", "Starts the macro (F1)", 1],
	["pause unpause", CmdPause, "pause", "Pauses or resumes the macro (F2)", 1],
	["stop reload", CmdStop, "stop", "Stops the macro (F3)", 1],
	["rejoin", CmdRejoin, "rejoin (seconds)", "Closes Roblox and joins again, after an optional wait", 1],
	["close", CmdClose, "close [window]", "Closes a window, e.g. ``close Roblox``", 1],
	["keep", CmdKeep, "keep", "Keeps the old amulet when the game asks", 1],
	["replace", CmdReplace, "replace", "Takes the new amulet when the game asks", 1],
	["planters planter", CmdPlanters, "planters", "Placed planters and their timers, and commands to change them", 1],
	["timers timer time", CmdTimers, "timers", "The macro's timers, and commands to change them", 1],
	["blender", CmdBlender, "blender", "Blender items and timers", 1],
	["shrine", CmdShrine, "shrine", "Wind Shrine donations", 1],
	["memorymatch mm", CmdMemoryMatch, "mm", "Memory Match games and ignored items", 1],
	["finditem", CmdFindItem, "finditem [item]", "Finds an item in your inventory and sends a picture", 1],
	["log", CmdLog, "log", "Uploads debug_log.txt", 1],
	["prefix", CmdPrefix, "prefix [new]", "Changes the command prefix (up to 3 characters)", 1],
	["set", CmdSet, "set [setting] [value]", "Changes a setting (``help set`` lists them)", 2],
	["get", CmdGet, "get [setting]", "Shows a setting (never a webhook, token or private link)", 2],
	["send", CmdSend, "send [keys]", "Presses keys (AutoHotkey ``Send``)", 2],
	["click", CmdClick, "click [options]", "Clicks (AutoHotkey ``Click``; ``click mode screen|window|client|relative``)", 2],
	["activate", CmdActivate, "activate [window]", "Brings a window to the front", 2],
	["minimize minimise", CmdMinimize, "minimize [window]", "Minimizes a window", 2],
	["shiftlock", CmdShiftLock, "shiftlock [on/off]", "Turns Shift Lock on or off in the game", 2],
	["upload", CmdUpload, "upload [file]", "Uploads a file or folder (not one holding your settings)", 2],
	["download", CmdDownload, "download [folder]", "Saves the attached file in a folder", 2],
	["debug debuglog", CmdDebug, "debug", "Sends a debug report", 2],
	["restart", CmdRestart, "restart", "Restarts the computer", 2]]

StatusQueue := [], LastStatus := "", LastColour := 9280698, LiveColour := 0
OnExit(Leaving)
OnMessage(0x4A, ReportChannelPost, 255)
OnMessage(0xC2, StatusArrived, 255)
OnMessage(0x5552, IntChanged, 255)
OnMessage(0x5553, StrChanged, 255)
OnMessage(0x5556, HeartbeatAsk)
OnMessage(0x5559, ItemFound)
if !TESTING
	SetTimer MinutePicture, 60000

if (S["discordCheck"] = 1)
	discord.SendEmbed("Status messages from the engine will appear in this channel.", COLOUR_GOOD, , , , , "Waggle Engine is online", "Engine")

Loop {
	while StatusQueue.Length
		ShowStatus(StatusQueue.RemoveAt(1))
	if (Mod(A_Index, 5) = 0)
		ReadCommands()
	while command_buffer.Length
		RunCommand(command_buffer.RemoveAt(1))
	if (Mod(A_Index, 30) = 0)       ; every 3 s: Discord allows about one edit a second, this leaves room for the rest
		LiveHoney()
	Sleep 100
}

; =====================================================================================================================
; status lines
; =====================================================================================================================

ShowStatus(line) {
	global LastStatus
	text := SubStr(line, InStr(line, "] ") + 2)     ; after "[MM/DD][hh:mm:ss] "
	p := InStr(text, ": "), state := p ? SubStr(text, 1, p - 1) : Trim(text), details := p ? SubStr(text, p + 2) : ""
	LastStatus := StrReplace(text, "`n", " - ")
	WriteLog(StrReplace(line, "`n", " - "))
	if (S["discordCheck"] = 1)
		try PostStatus(text, state, details)
	try NightNotice(text)
}

PostStatus(text, state, details) {
	global LastColour, LiveColour
	static rainbow := [16711680, 16744192, 16776960, 65280, 255, 4915330, 9699539], turn := 0
	kind := StatusKind(state, details, text)
	colour := (S["WebhookEasterEgg"] = 1) ? rainbow[turn := Mod(turn, 7) + 1] : kind[1]
	LastColour := colour
	ping := WantsPing(state, details, text) ? "<@" S["discordUID"] ">" : ""
	if (details != "")
		title := discord.Esc(state), message := StrReplace(discord.Esc(details), " - ", " \u00B7 ")
	else
		title := discord.Esc(state), message := ""
	if (StrLen(title) > 200)
		message := title "\n" message, title := "Status"
	channel := ""
	pBM := StatusPicture(state, details, text, ping != "", &channel)
	discord.SendEmbed(message, colour, ping, pBM, channel, , title, kind[2])
	if (pBM > 0)
		Gdip_DisposeImage(pBM)
	; the live honey message follows gathering and converting
	if (S["ssCheck"] = 1) {
		if (S["HoneyUpdateSSCheck"] = 1 && ((state = "Gathering" && !InStr(details, "Ended"))
			|| (state = "Converting" && !InStr(details, "Refreshed") && !InStr(details, "Emptied"))))
			LiveColour := colour
		else if (state != "Detected")
			LiveColour := 0
	}
}

; [colour, name] for a status: the first rule that matches wins
StatusKind(state, details, text) {
	static rules := [
		; colour, name, states, words in the details, words anywhere
		[15759493, "Problem", "Disconnected|You Died|Failed|Error|Aborting|Missing|Canceling", "Phantom|No Balloon Convert", ""],
		[10778600, "Boss", "", "Tunnel Bear|King Beetle|Vicious Bee|Snail|Crab|Mondo|Commando", ""],
		[11836142, "Planters", "Placing|Collecting|Holding", "Planter", ""],
		[16103739, "Heads-up", "Interrupted|Reporting|Warning", "", ""],
		[4052725, "Gathering", "Gathering", "", ""],
		[15899234, "Converting", "Converting", "", ""],
		[6345620, "Done", "Boosted|Looting|Keeping|Claimed|Completed|Collected|Obtained", "", "confirmed|found"],
		[16765818, "Quests", "Starting", "", ""],
		[7043225, "Engine", "Startup|GUI|Detected|Closing|Begin|End", "", ""]]
	for r in rules
		if ((r[3] != "" && InStr("|" r[3] "|", "|" state "|")) || HasWord(details, r[4]) || HasWord(text, r[5]))
			return [r[1], r[2]]
	return [9280698, "Status"]
}

HasWord(text, words) {
	if (words != "")
		for w in StrSplit(words, "|")
			if InStr(text, w)
				return true
	return false
}

WantsPing(state, details, text) {
	if (S["criticalCheck"] != 1 || S["discordUID"] = "")
		return false
	return (S["CriticalErrorPingCheck"] = 1 && state = "Error")
		|| (S["DisconnectPingCheck"] = 1 && InStr(text, "Disconnected"))
		|| (S["GameFrozenPingCheck"] = 1 && InStr(text, "Resetting: Character") && RegExMatch(details, "(\d+)\s*$", &m) && Mod(m[1], 10) = 5)
		|| (S["PhantomPingCheck"] = 1 && InStr(text, "Phantom"))
		|| (S["UnexpectedDeathPingCheck"] = 1 && state = "You Died")
		|| (S["EmergencyBalloonPingCheck"] = 1 && InStr(text, "No Balloon Convert"))
		|| (S["PlanterSSCheck"] = 1 && state = "Holding" && InStr(text, "Planter"))
		|| (state = "Obtained" && InStr(text, "Amulet"))
}

; a picture to go with a status, or 0. The daily honey leaderboard goes to the report channel (bot mode).
StatusPicture(state, details, text, pinged, &channel) {
	if (S["ssCheck"] != 1)
		return 0
	board := (S["HoneySSCheck"] = 1 && InStr(text, "Reporting: Daily Honey LB"))
	if (board && S["discordMode"] = 1)
		channel := (StrLen(S["ReportChannelID"]) < 17) ? S["MainChannelID"] : S["ReportChannelID"]
	if ((S["CriticalSSCheck"] = 1 && pinged)
		|| (S["AmuletSSCheck"] = 1 && InStr(text, "Amulet"))
		|| (S["MachineSSCheck"] = 1 && state = "Collected")
		|| (S["BalloonSSCheck"] = 1 && text = "Converting: Balloon")
		|| (S["ViciousSSCheck"] = 1 && InStr(text, "Completed: Vicious Bee"))
		|| (S["DeathSSCheck"] = 1 && state = "You Died")
		|| (state = "Detected" && InStr(text, "Night"))
		|| (S["PlanterSSCheck"] = 1 && (state = "Detected" || state = "Screenshot" || state = "Holding") && InStr(text, "Planter"))
		|| board
		|| (S["ssDebugging"] = 1 && (state = "Placing" || state = "Collecting" || state = "Failed" || InStr(text, "Next Quest Step"))))
		return GamePicture()
	if (S["HoneyUpdateSSCheck"] = 1) {
		if (state = "Gathering" && !InStr(details, "Ended"))
			return HoneyPicture(true, false)
		if (state = "Converting" && details = "Backpack")
			return HoneyPicture(true, true)
	}
	return 0
}

; the Roblox window, or every screen when there is no Roblox window
GamePicture() {
	if TESTING
		return TestPicture()
	hwnd := GetRobloxHWND(), GetRobloxClientPos(hwnd)
	return Gdip_BitmapFromScreen((windowWidth > 0) ? (windowX "|" windowY "|" windowWidth "|" windowHeight) : 0)
}

; the honey counter and/or the backpack bar from the top of the game window, or 0 without a usable window
HoneyPicture(honey := true, bag := true) {
	if TESTING
		return TestPicture()
	hwnd := GetRobloxHWND(), GetRobloxClientPos(hwnd), top := GetYOffset(hwnd)
	if (windowWidth <= 500)
		return 0
	pBM := Gdip_CreateBitmap(294, (honey ? 36 : 0) + (bag ? 35 : 0)), G := Gdip_GraphicsFromImage(pBM)
	if honey
		p := Gdip_BitmapFromScreen(windowX + windowWidth // 2 - 300 "|" windowY + top "|294|36"), Gdip_DrawImage(G, p), Gdip_DisposeImage(p)
	if bag
		p := Gdip_BitmapFromScreen(windowX + windowWidth // 2 "|" windowY + top "|294|35"), Gdip_DrawImage(G, p, 0, honey ? 36 : 0), Gdip_DisposeImage(p)
	Gdip_DeleteGraphics(G)
	return pBM
}

; one message that is edited with the latest honey and backpack while the macro gathers or converts
LiveHoney() {
	static id := ""
	if (S["HoneyUpdateSSCheck"] != 1 || !LiveColour || S["discordCheck"] != 1)
		return id := ""
	if !(pBM := HoneyPicture(true, true))
		return
	payload := '{"embeds": [{"title": "\u2B22  Honey and pollen", "color": ' LiveColour ', "footer": {"text": "Waggle Hub \u00B7 Live"}, '
		. '"timestamp": "' Stamp() '", "image": {"url": "attachment://honey.png"}}]}'
	discord.CreateFormData(&post, &type, [Map("name", "payload_json", "content-type", "application/json", "content", payload)
		, Map("name", "files[0]", "filename", "honey.png", "content-type", "image/png", "pBitmap", pBM)])
	Gdip_DisposeImage(pBM)
	try {
		if (id != "")
			discord.EditMessageAPI(id, post, type)
		else if ((reply := discord.SendMessageAPI(post, type)) && (m := JSON.parse(reply)).Has("id"))
			id := m["id"]
	}
}

; a framed picture of the game every minute while the macro runs ([Status] WaggleMinuteShots = 1)
MinutePicture() {
	if (S["MacroState"] != 2 || S["discordCheck"] != 1 || IniRead(CONFIG, "Status", "WaggleMinuteShots", 0) != 1)
		return
	if !(hwnd := GetRobloxHWND())
		return
	pGame := WaggleCaptureClient(hwnd)
	if (!pGame || IsDark(pGame)) {      ; the window capture can come back black: take it from the screen then
		try {
			GetRobloxClientPos(hwnd)
			pScreen := Gdip_BitmapFromScreen(windowX "|" windowY "|" windowWidth "|" windowHeight)
			if pGame
				Gdip_DisposeImage(pGame)
			pGame := pScreen
		}
	}
	if !pGame
		return
	pBM := FramePicture(pGame), Gdip_DisposeImage(pGame)
	try discord.SendEmbed(StrReplace(discord.Esc(LastStatus != "" ? LastStatus : "Running"), " - ", " \u00B7 "), LastColour, , pBM, , , "Live \u00B7 " FormatTime(, "HH:mm"), "Live picture")
	Gdip_DisposeImage(pBM)
}

IsDark(pBM) {                           ; almost all black (64 spots)
	w := Gdip_GetImageWidth(pBM), h := Gdip_GetImageHeight(pBM), sum := 0
	Loop 8 {
		y := (A_Index * 2 - 1) * h // 16
		Loop 8 {
			c := Gdip_GetPixel(pBM, (A_Index * 2 - 1) * w // 16, y)
			sum += Max((c >> 16) & 255, (c >> 8) & 255, c & 255)
		}
	}
	return (sum / 64 < 18)
}

; the game picture in a Waggle Hub frame: time and date on top, the last status and the session underneath
FramePicture(pGame) {
	gw := 1280, gh := Round(Gdip_GetImageHeight(pGame) * gw / Gdip_GetImageWidth(pGame))
	m := 24, top := 96, W := gw + 2 * m, H := gh + top + m + 44
	pBM := Gdip_CreateBitmap(W, H), G := Gdip_GraphicsFromImage(pBM)
	Gdip_SetSmoothingMode(G, 4), Gdip_SetInterpolationMode(G, 7), Gdip_SetTextRenderingHint(G, 4)
	Gdip_GraphicsClear(G, 0xff0a1122)
	b := Gdip_BrushCreateSolid(0xff141f37), Gdip_FillRoundedRectangle(G, b, m, 16, gw, 64, 14), Gdip_DeleteBrush(b)
	b := Gdip_BrushCreateSolid(0xfff5b93b), Gdip_FillRoundedRectangle(G, b, m + 18, 34, 28, 28, 7), Gdip_DeleteBrush(b)
	Gdip_TextToGraphics(G, "Waggle Hub", "x" (m + 58) " y27 s26 Bold cfff5b93b NoWrap", "Segoe UI", 400, 44)
	Gdip_TextToGraphics(G, "Live game picture", "x" (m + 230) " y33 s19 cff8d9cba NoWrap", "Segoe UI", 400, 40)
	Gdip_TextToGraphics(G, FormatTime(, "HH:mm"), "x" (m + gw - 420) " y22 s34 Bold cffeef3fb Right NoWrap", "Segoe UI", 400, 50)
	Gdip_TextToGraphics(G, FormatTime(, "dddd d MMMM yyyy"), "x" (m + gw - 760) " y31 s19 cff8d9cba Right NoWrap", "Segoe UI", 330, 40)
	pen := Gdip_CreatePen(0xfff5b93b, 3), Gdip_DrawRoundedRectangle(G, pen, m - 2, top - 2, gw + 3, gh + 3, 6), Gdip_DeletePen(pen)
	Gdip_DrawImage(G, pGame, m, top, gw, gh)
	st := (LastStatus != "") ? StrReplace(LastStatus, " - ", " " Chr(0xB7) " ") : "Running"
	b := Gdip_BrushCreateSolid(0xff000000 | LastColour), Gdip_FillEllipse(G, b, m + 2, top + gh + 21, 14, 14), Gdip_DeleteBrush(b)
	Gdip_TextToGraphics(G, st, "x" (m + 26) " y" (top + gh + 12) " s20 cffeef3fb NoWrap", "Segoe UI", gw - 470, 40)
	rt := IniRead(CONFIG, "Status", "SessionRuntime", 0), hn := IniRead(CONFIG, "Status", "SessionTotalHoney", 0)
	stats := "Session " Floor(rt / 3600) "h " Format("{:02}", Mod(Floor(rt / 60), 60)) "m" ((hn != 0 && hn != "") ? ("   " Chr(0xB7) "   +" hn " honey") : "")
	Gdip_TextToGraphics(G, stats, "x" (m + gw - 460) " y" (top + gh + 14) " s18 cff8d9cba Right NoWrap", "Segoe UI", 460, 40)
	Gdip_DeleteGraphics(G)
	return pBM
}

; "Night detected" for the night webhook (private servers only)
NightNotice(text) {
	if (text != "Detected: Night" || S["NightAnnouncementCheck"] != 1 || S["PublicJoined"] = 1)
		return
	url := TESTING ? TESTURL : S["NightAnnouncementWebhook"]
	if (url = "")
		return
	link := S["PrivServer"], who := S["NightAnnouncementName"], ping := S["NightAnnouncementPingID"]
	embed := Map("author", Map("name", "Night Detected in " (who != "" ? who "'s " : "") "Server", "icon_url", "attachment://moon.png")
		, "description", "A Vicious Bee **may** be found in " (link != "" ? "[this server](" link ")" : "this server") "!"
		, "color", 0, "timestamp", Stamp())
	if (link != "")
		embed["author"]["url"] := link
	payload := Map("embeds", [embed])
	if (ping != "")
		payload["content"] := "<@" ping ">"
	discord.CreateFormData(&post, &type, [Map("name", "payload_json", "content-type", "application/json", "content", JSON.stringify(payload, 0))
		, Map("name", "files[0]", "filename", "moon.png", "content-type", "image/png", "pBitmap", Picture("moon"))])
	discord.SendMessageAPI(post, type, , url)
}

; ---- the debug log (the hub reads it to show what the macro is doing, so under the hub it is always written)
LogOn() => (S["DebugLogEnabled"] = 1 || EnvGet("WAGGLE_HUB") = "1")

WriteLog(line) {
	if !LogOn()
		return
	size := 0
	try f := FileOpen("settings\debug_log.txt", "a-d"), f.WriteLine(line), size := f.Length, f.Close()
	if (size > 8000000)
		TrimLog(4194304)
}

TrimLog(keep) {                         ; keep the last `keep` bytes, from the start of a line
	try {
		f := FileOpen("settings\debug_log.txt", "r-d"), f.Seek(-Min(keep, f.Length), 2), text := f.Read(), f.Close()
		text := SubStr(text, InStr(text, "`n") + 1)
		f := FileOpen("settings\debug_log.txt", "w-d"), f.Write(text), f.Close()
	}
}

; =====================================================================================================================
; Discord commands
; =====================================================================================================================

ReadCommands() {
	static seen := 0
	if !TESTING
		return (S["discordMode"] = 1) ? discord.GetCommands(S["MainChannelID"]) : 0
	if !FileExist("commands.txt")
		return
	Loop Read "commands.txt"
		if (A_Index > seen && A_LoopReadLine != "")
			seen := A_Index, command_buffer.Push({content: A_LoopReadLine, id: "1" A_Index, url: "", user_id: "100000000000000001"})
}

RunCommand(message) {
	body := Trim(SubStr(message.content, StrLen(commandPrefix) + 1))
	c := {id: message.id, url: message.url, words: []}
	Loop Parse body, A_Space
		if (A_LoopField != "")
			c.words.Push(A_LoopField)
	c.name := c.words.Length ? c.words[1] : "help"
	c.rest := Trim(SubStr(body, StrLen(c.words.Length ? c.words[1] : "") + 1))
	if !Allowed(message.user_id)
		return Bad(c, "Only <@" S["discordUIDCommands"] "> can use commands.")
	for cmd in COMMANDS
		for alias in StrSplit(cmd[1], " ")
			if (alias = c.name) {
				try
					cmd[2](c)
				catch as e
					Bad(c, "That didn't work: " discord.Esc(e.Message))
				return
			}
	Bad(c, Tick(commandPrefix c.name) " is not a command. " Tick(commandPrefix "help") " lists them.")
}

Allowed(user) {
	who := S["discordUIDCommands"]
	if (who = "")
		return true
	if (SubStr(who, 1, 1) != "&")
		return (who = user)
	try {
		channel := JSON.parse(discord.GetChannel(S["MainChannelID"]))
		for role in JSON.parse(discord.GetMember(channel["guild_id"], user))["roles"]
			if (role = SubStr(who, 2))
				return true
	}
	return false
}

Arg(c, n) => (c.words.Length > n) ? c.words[n + 1] : ""
Tick(s) => "``" discord.Esc(s) "``"
Reply(c, text) => discord.SendEmbed(text, COLOUR_INFO, , , , c.id)
Bad(c, text) => discord.SendEmbed(text, COLOUR_BAD, , , , c.id)
Slot(n) => (n ~= "^[123]$")
SlotProblem(c, n, what) => Bad(c, (n = "") ? "Say which slot to " what " (1, 2 or 3)." : "The slot must be 1, 2 or 3 (you wrote " Tick(n) ").")

Embed(title, text := "", colour := 10778600, fields := 0) {
	e := Map("title", Chr(0x2B22) "  " title, "color", colour, "timestamp", Stamp(), "footer", Map("text", "Waggle Hub " Chr(0xB7) " Commands"))
	if (text != "")
		e["description"] := text
	if fields
		e["fields"] := fields
	return e
}

Field(name, value, inline := true) => Map("name", name, "value", (value = "") ? "-" : value, "inline", inline ? JSON.true : JSON.false)

; embeds (and pictures: [[file name, bitmap], ...]) as a reply to the command
SendEmbeds(c, embeds, pictures := 0) {
	payload := Map("embeds", embeds, "allowed_mentions", Map("parse", []))
	if c
		payload["message_reference"] := Map("message_id", c.id, "fail_if_not_exists", JSON.false)
	text := JSON.stringify(payload, 0)
	if !pictures
		return discord.SendMessageAPI(text)
	parts := [Map("name", "payload_json", "content-type", "application/json", "content", text)]
	for i, p in pictures
		parts.Push(Map("name", "files[" (i - 1) "]", "filename", p[1], "content-type", "image/png", "pBitmap", p[2]))
	discord.CreateFormData(&post, &type, parts)
	return discord.SendMessageAPI(post, type)
}

; ---- help
CmdHelp(c) {
	what := Arg(c, 1)
	if (what ~= "i)^(s|set|settings)$")
		return HelpSettings(c)
	if (what = "priority")
		return SendEmbeds(c, [Embed("Priority list", "The order the macro does its tasks in. To change it:`n``" commandPrefix "set priority [8 digits]``"
			. " (each digit 1-8 once, ``default`` for the usual order). The usual order:`n" PriorityText("12345678"), COLOUR_DARK)])
	advanced := (what ~= "i)^a(d(v(anced)?)?)?$")
	fields := []
	for cmd in COMMANDS
		if (cmd[5] = (advanced ? 2 : 1))
			fields.Push(Field(commandPrefix cmd[3], cmd[4]))
	SendEmbeds(c, [Embed(advanced ? "Advanced commands" : "Commands", advanced ? "" : "More: ``" commandPrefix "help advanced``", COLOUR_INFO, fields)])
}

HelpSettings(c) {
	(lists := Map()).CaseSense := 0
	for name, rule in RULES
		lists[rule.section] := (lists.Has(rule.section) ? lists[rule.section] : "**__" rule.section "__**") "`n" rule.name
	embeds := [], text := ""
	for section, list in lists {
		if (StrLen(text) + StrLen(list) > 4000)
			embeds.Push(text), text := ""
		text .= (text != "" ? "`n`n" : "") SubStr(list, 1, 4000)
	}
	embeds.Push(text)
	for i, t in embeds      ; one message each: Discord allows 6000 characters a message
		SendEmbeds(i = 1 ? c : 0, [Embed("Settings for " commandPrefix "set" (embeds.Length > 1 ? " (" i "/" embeds.Length ")" : ""), t, COLOUR_INFO)])
}

PriorityText(digits) {
	static names := ["Night", "Mondo", "Planter", "Bugrun", "Collect", "QuestRotate", "Boost", "GoGather"]
	text := "``````"
	for i, d in StrSplit(digits)
		text .= "`n" i " - " names[d]
	return text "`n``````"
}

; ---- screen and windows
CmdScreenshot(c) {
	static mode := "All"
	if (Arg(c, 1) = "mode") {
		if !(Arg(c, 2) ~= "i)^(all|window|screen)$")
			return Bad(c, "The mode must be ``all``, ``window`` or ``screen``.")
		mode := StrTitle(Arg(c, 2))
		return Reply(c, "Screenshots now show: " mode)
	}
	if TESTING
		pBM := TestPicture()
	else if (mode = "Window") {
		WinGetClientPos &x, &y, &w, &h, "A"
		pBM := Gdip_BitmapFromScreen((w > 0) ? (x "|" y "|" w "|" h) : 0)
	} else
		pBM := Gdip_BitmapFromScreen(mode = "Screen" ? 1 : 0)
	discord.SendImage(pBM, "ss.png", c.id)
	Gdip_DisposeImage(pBM)
}

WindowFor(c) {
	if (c.rest = "")
		return (Bad(c, "Say which window, e.g. " Tick(commandPrefix c.name " Roblox") "."), 0)
	DetectHiddenWindows 0
	if !(hwnd := WinExist(c.rest))
		return (Bad(c, "No window called " Tick(c.rest) " was found."), 0)
	return hwnd
}

CmdClose(c) {
	if !(hwnd := WindowFor(c))
		return
	DetectHiddenWindows 1
	pid := WinGetPID("ahk_id " hwnd), engine := WinExist(ENGINE)
	if (pid = ProcessExist() || (engine && pid = WinGetPID("ahk_id " engine)))
		return Bad(c, "Waggle Hub's own windows can't be closed this way. Use " Tick(commandPrefix "stop") ".")
	title := WinGetTitle("ahk_id " hwnd)
	if !TESTING
		Loop 3
			if WinExist("ahk_id " hwnd)
				WinKill
	Reply(c, "Closed " Tick(title))
}

CmdActivate(c) {
	if !(hwnd := WindowFor(c))
		return
	if !TESTING
		WinActivate "ahk_id " hwnd
	Reply(c, "Brought " Tick(WinGetTitle("ahk_id " hwnd)) " to the front")
}

CmdMinimize(c) {
	if !(hwnd := WindowFor(c))
		return
	if !TESTING
		WinMinimize "ahk_id " hwnd
	Reply(c, "Minimized " Tick(WinGetTitle("ahk_id " hwnd)))
}

; ---- the engine
EngineWindow() {
	DetectHiddenWindows 1
	return WinExist(ENGINE)
}

TellEngine(c, msg, w, said) {
	if !(h := EngineWindow())
		return Bad(c, "The engine isn't running.")
	PostMessage msg, w, 0, , "ahk_id " h
	Reply(c, said)
}

AskEngine(msg, w, wait := 2000) {
	if !(h := EngineWindow())
		return "none"
	try
		return SendMessage(msg, w, 0, , "ahk_id " h, , , , wait)
	catch
		return "late"
}

CmdStart(c) => (S["MacroState"] != 0) ? Bad(c, "The macro is already running.") : TellEngine(c, 0x5550, 1, "Starting the macro...")
CmdStop(c) => TellEngine(c, 0x5550, 3, "Stopping the macro...")
CmdPause(c) => (S["MacroState"] = 0) ? Bad(c, "The macro isn't running.")
	: TellEngine(c, 0x5550, 2, (S["MacroState"] = 2) ? "Pausing the macro..." : "Resuming the macro...")

CmdRejoin(c) {
	wait := Arg(c, 1)
	if (wait != "" && !(wait ~= "^\d+$" && wait <= 600))
		return Bad(c, "The wait must be a whole number of seconds, at most 600 (you wrote " Tick(wait) ").")
	TellEngine(c, 0x5557, wait = "" ? 0 : wait, (wait > 0) ? "Rejoining in " wait " seconds" : "Rejoining...")
}

CmdKeep(c) => Amulet(c, 1)
CmdReplace(c) => Amulet(c, 2)
Amulet(c, choice) {
	r := AskEngine(0x5558, choice)
	if (r = "none")
		Bad(c, "The engine isn't running.")
	else if (r = "late")
		Bad(c, "The engine didn't answer in time.")
	else if (r = 1)
		Reply(c, (choice = 1) ? "Kept the old amulet" : "Took the new amulet")
	else if (r = 2)
		Bad(c, "No Roblox window found.")
	else
		Bad(c, "The game isn't asking to keep or replace an amulet.")
}

CmdShiftLock(c) {
	on := Arg(c, 1)
	if !(on ~= "i)^(on|off|1|0)$")
		return Bad(c, "Say ``on`` or ``off``.")
	on := (on = "on" || on = "1") ? 1 : 0
	r := AskEngine(0x5551, on)
	if (r = "none")
		Bad(c, "The engine isn't running.")
	else if (r = "late")
		Bad(c, "The engine didn't answer in time.")
	else if (r = 2)
		Bad(c, "No Roblox window found.")
	else
		Reply(c, "Shift Lock " (on ? "on" : "off"))
}

CmdFindItem(c) {
	static items := ["Cog", "Ticket", "SprinklerBuilder", "BeequipCase", "Gumdrops", "Coconut", "Stinger", "Snowflake", "MicroConverter", "Honeysuckle", "Whirligig", "FieldDice", "SmoothDice", "LoadedDice", "JellyBeans", "RedExtract", "BlueExtract", "Glitter", "Glue", "Oil", "Enzymes", "TropicalDrink", "PurplePotion", "SuperSmoothie", "MarshmallowBee", "Sprout", "MagicBean", "FestiveBean", "CloudVial", "NightBell", "BoxOFrogs", "AntPass", "BrokenDrive", "7ProngedCog", "RoboPass", "Translator", "SpiritPetal", "Present", "Treat", "StarTreat", "AtomicTreat", "SunflowerSeed", "Strawberry", "Pineapple", "Blueberry", "Bitterberry", "Neonberry", "MoonCharm", "GingerbreadBear", "AgedGingerbreadBear", "WhiteDrive", "RedDrive", "BlueDrive", "GlitchedDrive", "ComfortingVial", "InvigoratingVial", "MotivatingVial", "RefreshingVial", "SatisfyingVial", "PinkBalloon", "RedBalloon", "WhiteBalloon", "BlackBalloon", "SoftWax", "HardWax", "CausticWax", "SwirledWax", "Turpentine", "PaperPlanter", "TicketPlanter", "FestivePlanter", "PlasticPlanter", "CandyPlanter", "RedClayPlanter", "BlueClayPlanter", "TackyPlanter", "PesticidePlanter", "HeatTreatedPlanter", "HydroponicPlanter", "PetalPlanter", "ThePlanterOfPlenty", "BasicEgg", "SilverEgg", "GoldEgg", "DiamondEgg", "MythicEgg", "StarEgg", "GiftedSilverEgg", "GiftedGoldEgg", "GiftedDiamondEgg", "GiftedMythicEgg", "RoyalJelly", "StarJelly", "BumbleBeeEgg", "BumbleBeeJelly", "RageBeeJelly", "ShockedBeeJelly"]
	if (c.rest = "")
		return Bad(c, "Say which item, e.g. " Tick(commandPrefix "finditem gumdrops") ".")
	best := "", bestDistance := 7
	for i, item in items
		if ((d := Distance(StrLower(StrReplace(c.rest, " ")), StrLower(item))) < bestDistance)
			best := i, bestDistance := d
	if (best = "")
		return Bad(c, Tick(c.rest) " doesn't look like an item name.")
	if !(h := EngineWindow())
		return Bad(c, "The engine isn't running.")
	Reply(c, "Looking for " items[best] " in your inventory...")
	PostMessage 0x5559, best, 0, , "ahk_id " h
}

Distance(a, b) {                        ; edits needed to turn one word into the other
	prev := []
	Loop StrLen(b) + 1
		prev.Push(A_Index - 1)
	Loop Parse a {
		cur := [A_Index], ca := A_LoopField
		Loop Parse b
			cur.Push(Min(prev[A_Index + 1] + 1, cur[A_Index] + 1, prev[A_Index] + (ca != A_LoopField)))
		prev := cur
	}
	return prev[prev.Length]
}

CmdDebug(c) {
	static os := "", cpu := "", ram := ""
	if (os = "") {
		try for item in ComObjGet("winmgmts:").ExecQuery("SELECT * FROM Win32_OperatingSystem")
			os := Trim(RegExReplace(item.Caption, "i)^Microsoft\s*"))
		try for item in ComObjGet("winmgmts:").ExecQuery("SELECT * FROM Win32_Processor")
			cpu := Trim(item.Name)
		mem := Buffer(64, 0), NumPut("uint", 64, mem), DllCall("kernel32\GlobalMemoryStatusEx", "ptr", mem)
		ram := Round(NumGet(mem, 8, "int64") / 1073741824, 1) " GB"
	}
	saved := ClipboardAll()             ; the engine hands the report over on the clipboard: put the player's back after
	A_Clipboard := ""
	r := TESTING ? (A_Clipboard := "Waggle test report%OS%%CPU%%RAM%", 1) : AskEngine(0x5560, 1, 5000)
	text := A_Clipboard
	A_Clipboard := saved
	if (r = "none")
		return Bad(c, "The engine isn't running.")
	if (r != 1 || text = "")
		return Bad(c, "The engine didn't answer in time.")
	text := StrReplace(text, "%OS%", "`n- OS: " os " (" (A_Is64bitOS ? "64" : "32") "-bit)")
	text := StrReplace(text, "%CPU%", "`n- CPU: " cpu)
	text := StrReplace(text, "%RAM%", "`n- RAM: " ram)
	if (StrLen(text) > 1900) {          ; too long for one message: send it as a file
		file := A_Temp "\waggle_debug_report.txt"
		try FileDelete file
		FileAppend text, file, "UTF-8"
		return discord.SendFile(file, c.id)
	}
	SendEmbeds(c, [Embed("Debug report", "For help, ask in [the Waggle Hub Discord](" OURDISCORD ").`n``````" text "`n``````", COLOUR_INFO)])
}

; ---- keys, mouse, files and the computer (only for whoever may use commands)
CmdSend(c) {
	if (c.rest = "")
		return Bad(c, "Say which keys, e.g. " Tick(commandPrefix "send {Esc}") ".")
	if !TESTING
		Send c.rest
	Reply(c, "Sent " Tick(c.rest))
}

CmdClick(c) {
	if (Arg(c, 1) = "mode") {
		if !(Arg(c, 2) ~= "i)^(screen|relative|window|client)$")
			return Bad(c, "The mode must be ``screen``, ``relative``, ``window`` or ``client``.")
		CoordMode "Mouse", Arg(c, 2)
		return Reply(c, "Clicks now use " StrTitle(Arg(c, 2)) " positions")
	}
	if !TESTING
		Click c.rest                    ; "WheelUp 5" scrolls five times
	Reply(c, "Clicked" (c.rest != "" ? " " Tick(c.rest) : ""))
}

CmdLog(c) => discord.SendFile("settings\debug_log.txt", c.id)

CmdUpload(c) {
	path := RTrim(c.rest, "\/")
	if (path = "")
		return Bad(c, "Say which file, e.g. " Tick(commandPrefix "upload settings\debug_log.txt") ".")
	if HoldsSecrets(path)
		return Bad(c, Tick(path) " holds your webhook or bot token, so it isn't uploaded.")
	discord.SendFile(path, c.id)
}

; true for the settings file, a folder holding it, or any file containing the webhook or bot token
HoldsSecrets(path) {
	attr := FileExist(path)
	if (attr = "")
		return false
	if InStr(attr, "D") {
		Loop Files path "\wh_config.ini", "R"
			return true
		return false
	}
	if (path ~= "i)wh_config\.ini$")
		return true
	if (FileGetSize(path) > 10485760)
		return false
	try text := FileRead(path)
	catch
		return false
	for key in ["webhook", "bottoken", "NightAnnouncementWebhook"]
		if (StrLen(S[key]) > 8 && InStr(text, S[key]))
			return true
	return false
}

CmdDownload(c) {
	if (c.url = "")
		return Bad(c, "Attach the file to the message.")
	folder := RTrim(StrReplace(c.rest, "/", "\"), "\")
	if (folder = "")
		return Bad(c, "Say which folder to save it in.")
	note := ""
	if !FileExist(folder) {
		try
			DirCreate(folder), note := "Made the folder " Tick(folder) "\n"
		catch as e
			return Bad(c, "Couldn't make the folder: " discord.Esc(e.Message))
	}
	SplitPath c.url, &name
	name := RegExReplace(name, "\?.*$")
	try {
		if !TESTING
			Download c.url, folder "\" name
		Reply(c, note "Saved " Tick(folder "\" name))
	} catch as e
		Bad(c, "Couldn't save it: " discord.Esc(e.Message))
}

CmdRestart(c) {
	Reply(c, "Restarting the computer...")
	if !TESTING
		Shutdown 6
}

; ---- settings
CmdPrefix(c) {
	new := SubStr(Arg(c, 1), 1, 3)
	if (new = "")
		return Bad(c, "Say the new prefix, e.g. " Tick(commandPrefix "prefix !") ".")
	SetSetting("commandPrefix", new, "Status")
	Reply(c, "Commands now start with " Tick(new) (StrLen(Arg(c, 1)) > 3 ? "\nA prefix can be at most 3 characters." : ""))
}

CmdSet(c) {
	name := Arg(c, 1)
	if (name = "bugrun") {
		on := Arg(c, 2)
		if !(on ~= "i)^(on|off|1|0)$")
			return Bad(c, Tick(commandPrefix "set bugrun") " must be followed by ``on`` or ``off``.")
		on := (on = "on" || on = "1") ? 1 : 0
		for bug in ["Ladybugs", "RhinoBeetles", "Spider", "Mantis", "Scorpions", "Werewolf"]
			SetSetting("Bugrun" bug "Check", on, "Collect")
		return Reply(c, "Bug runs " (on ? "on" : "off") " (ladybugs, rhino beetles, spider, mantis, scorpions, werewolf)")
	}
	if (name ~= "i)^priority(list(numeric)?)?$")
		return SetPriority(c, Arg(c, 2))
	if !RULES.Has(name)
		return Bad(c, Tick(name = "" ? "<blank>" : name) " is not a setting this command can change. " Tick(commandPrefix "help set") " lists them.")
	rule := RULES[name]
	value := Trim(SubStr(c.rest, StrLen(name) + 1))
	if !(value ~= rule.check)
		return Bad(c, Tick(value = "" ? "<blank>" : value) " is not a value " Tick(rule.name) " takes.")
	SetSetting(rule.name, (value = "<blank>") ? "" : value, rule.section)
	Reply(c, "Set " Tick(rule.name) " to " (IsSecret(rule.name) ? "the new value (hidden)" : Tick(value)))
}

SetPriority(c, digits) {
	if (digits = "default")
		digits := "12345678"
	ok := (digits ~= "^[1-8]{8}$")
	Loop Parse digits
		ok := ok && (StrLen(digits) - StrLen(StrReplace(digits, A_LoopField)) = 1)
	if !ok
		return Bad(c, Tick(digits = "" ? "<blank>" : digits) " is not a priority list: use each digit from 1 to 8 once. " Tick(commandPrefix "help priority") " explains it.")
	SetSetting("PriorityListNumeric", digits, "Settings")
	SendEmbeds(c, [Embed("New priority list", PriorityText(digits) "`nnumbers: ``" digits "``", COLOUR_DARK)])
}

CmdGet(c) {
	name := StrReplace(c.rest, " ")
	if (name ~= "i)^priority(list(numeric)?)?$") {
		digits := IniRead(CONFIG, "Settings", "PriorityListNumeric", "12345678")
		return SendEmbeds(c, [Embed("Priority list", PriorityText((digits ~= "^[1-8]{8}$") ? digits : "12345678") "`nnumbers: ``" digits "``", COLOUR_DARK)])
	}
	if IsSecret(name)
		return Bad(c, Tick(name) " is a webhook, token or private link, so it isn't shown here.")
	for section in StrSplit(IniRead(CONFIG), "`n", "`r")
		for key, value in ReadSection(section)
			if (key = name)
				return SendEmbeds(c, [Embed(key, (value = "") ? "<blank>" : value, COLOUR_INFO)])
	Bad(c, Tick(name = "" ? "<blank>" : name) " is not in the settings file.")
}

IsSecret(name) => (name ~= "i)^(webhook|bottoken|NightAnnouncementWebhook|PrivServer)$")

; ---- planters
CmdPlanters(c) {
	v := ReadSection("Planters"), what := Arg(c, 1), now := UnixNow()
	if (what ~= "i)^(harvest|release|smoking|clear|screenshot|ss)$")
		n := Arg(c, 2)
	else if (what ~= "i)^(add|sub|subtract)$")
		n := Arg(c, 3)
	else
		return PlanterList(c, v, now)
	if !Slot(n)
		return SlotProblem(c, n, what)
	placed := (v["PlanterName" n] != "" && v["PlanterName" n] != "None")
	if (what = "clear") {
		for key, value in Map("PlanterName", "None", "PlanterField", "None", "PlanterNectar", "None", "PlanterHarvestFull", ""
			, "PlanterHarvestTime", 2147483647, "PlanterEstPercent", 0, "PlanterGlitter", 0, "PlanterGlitterC", 0)
			SetSetting(key n, value, "Planters")
		return Reply(c, "Cleared planter slot " n)
	}
	if !placed
		return Bad(c, "There is no planter in slot " n ".")
	if (what ~= "i)^(harvest|release)$") {
		SetSetting("PlanterHarvestNow" n, 1, "Planters"), SetSetting("PlanterHarvestTime" n, now - 1, "Planters")
		return Reply(c, "The planter in slot " n " will be harvested next")
	}
	if (what = "smoking") {
		if (v["MPlanterHold" n] != 1 || IniRead(CONFIG, "Planters", "PlanterMode", 0) != 1)
			return Bad(c, "The planter in slot " n " isn't being held.")
		SetSetting("MPlanterSmoking" n, 1, "Planters")
		return Reply(c, "The held planter in slot " n " is now smoking")
	}
	if (what ~= "i)^(screenshot|ss)$") {
		SetSetting("PlanterSS" n, 1, "Planters")
		return Reply(c, "The macro will take a picture of the planter in slot " n)
	}
	if ((secs := Seconds(Arg(c, 2))) < 0)
		return BadTime(c, Arg(c, 2))
	due := Num(v["PlanterHarvestTime" n])
	due := (what = "add") ? Max(now, due) + secs : Max(now, due - secs)
	SetSetting("PlanterHarvestTime" n, due, "Planters")
	Reply(c, ((what = "add") ? "Added " Span(secs) " to" : "Took " Span(secs) " off") " the planter in slot " n "\nTime left: " Span(due - now))
}

PlanterList(c, v, now) {
	held := IniRead(CONFIG, "Planters", "PlanterMode", 0) = 1
	p := commandPrefix "planter "
	embeds := [Embed("Planters", "The planters the macro has placed. To change them:", COLOUR_INFO
		, [Field(p "harvest [n]", "Harvests slot n next, ready or not"), Field(p "add [h:m:s] [n]", "Adds time to slot n")
		, Field(p "sub [h:m:s] [n]", "Takes time off slot n"), Field(p "clear [n]", "Forgets the planter in slot n")
		, Field(p "smoking [n]", "Marks the held planter in slot n as smoking"), Field(p "screenshot [n]", "A picture of the planter in slot n")])]
	pictures := []
	Loop 3 {
		name := v["PlanterName" A_Index]
		if (name = "" || name = "None" || !StatusPictures.Has(name))
			continue
		left := Num(v["PlanterHarvestTime" A_Index]) - now
		state := (left > 0) ? Span(left) : (held && v["MPlanterSmoking" A_Index] = 1) ? "Smoking" : (held && v["MPlanterHold" A_Index] = 1) ? "Holding" : "Ready"
		e := Embed("Slot " A_Index, "", StatusPictures[name][3], [Field("Field", v["PlanterField" A_Index] " (" StrUpper(SubStr(v["PlanterNectar" A_Index], 1, 3)) ")")
			, Field("Time left", state), Field("Glitter used", (v["PlanterGlitter" A_Index] = 1) ? "Yes" : "No")])
		e["author"] := Map("name", StatusPictures[name][2], "icon_url", "attachment://" name ".png")
		embeds.Push(e), pictures.Push([name ".png", Picture(name)])
	}
	SendEmbeds(c, embeds, pictures.Length ? pictures : 0)
}

; ---- timers
CmdTimers(c) {
	v := ReadSection("Collect"), what := Arg(c, 1), now := UnixNow()
	if (what ~= "i)^(reset|ready)$")
		typed := SubStr(c.rest, StrLen(what) + 1)
	else if (what ~= "i)^(add|sub|subtract)$")
		typed := SubStr(c.rest, InStr(c.rest, Arg(c, 2), , StrLen(what) + 1) + StrLen(Arg(c, 2)))
	else
		return TimerList(c, v, now)
	typed := StrReplace(typed, " ")
	t := 0
	for timer in TIMERS
		if (typed ~= timer.typed) {
			t := timer
			break
		}
	if !t
		return Bad(c, Tick(typed = "" ? "<blank>" : typed) " is not a timer. " Tick(commandPrefix "timers") " lists them.")
	if (t.group != "mobs" && v[t.name "Check"] != 1)
		return Bad(c, t.shown " is turned off. Turn it on with " Tick(commandPrefix "set " t.name "Check 1") " first.")
	wait := Cooldown(t, v), done := (t.group = "mobs") ? "killed" : "collected"
	if (what = "reset") {
		SetSetting("Last" t.name, now, "Collect")
		return Reply(c, "Reset " t.shown ": it will be " done " again in " Span(wait))
	}
	if (what = "ready") {
		SetSetting("Last" t.name, 1, "Collect")
		return Reply(c, t.shown " will be " done " as soon as possible")
	}
	if ((secs := Seconds(Arg(c, 2))) < 0)
		return BadTime(c, Arg(c, 2))
	last := Num(v["Last" t.name])
	last := Round((what = "add") ? Max(now - wait, last) + secs : Max(now - wait, last - secs))
	SetSetting("Last" t.name, last, "Collect")
	Reply(c, ((what = "add") ? "Added " Span(secs) " to " : "Took " Span(secs) " off ") t.shown "\nTime left: " Span(last + wait - now))
}

TimerList(c, v, now) {
	p := commandPrefix "timer "
	embeds := [Embed("Timers", "The macro's timers. To change one:", COLOUR_INFO, [Field(p "reset [name]", "Starts it again, as if just done")
		, Field(p "ready [name]", "Makes it due now"), Field(p "add [h:m:s] [name]", "Adds time"), Field(p "sub [h:m:s] [name]", "Takes time off")])]
	pictures := []
	for group in ["mobs", "machines", "beesmas"] {
		fields := []
		for t in TIMERS
			if (t.group = group && (group = "mobs" || v[t.name "Check"] = 1)) {
				left := Num(v["Last" t.name]) + Cooldown(t, v) - now
				fields.Push(Field(t.shown, (left > 0) ? Span(left) : "Ready"))
			}
		if !fields.Length
			continue
		e := Embed(StatusPictures[group][2], "", StatusPictures[group][3], fields)
		e["author"] := Map("name", StatusPictures[group][2], "icon_url", "attachment://" group ".png"), e.Delete("title")
		embeds.Push(e), pictures.Push([group ".png", Picture(group)])
	}
	SendEmbeds(c, embeds, pictures)
}

; mobs come back sooner with the Monster Respawn Time bonus
Cooldown(t, v) {
	bonus := (v["MonsterRespawnTime"] != "") ? v["MonsterRespawnTime"] : S["MonsterRespawnTime"]
	return (t.group = "mobs") ? t.cooldown * (1 - (IsNumber(bonus) ? bonus : 0) / 100) : t.cooldown
}

; ---- blender, shrine, memory match
CmdBlender(c) {
	v := ReadSection("Blender"), what := Arg(c, 1), n := Arg(c, 2)
	if (what ~= "i)^(ready|clear)$") {
		if !Slot(n)
			return SlotProblem(c, n, what)
		if (what = "clear")
			for key, value in Map("BlenderItem", "None", "BlenderAmount", 0, "BlenderIndex", 1)
				SetSetting(key n, value, "Blender")
		SetSetting("BlenderCount" n, 0, "Blender"), SetSetting("BlenderTime" n, 0, "Blender"), SetSetting("BlenderRot", n, "Blender")
		if (what = "ready")
			SetSetting("BlenderEnd", 1, "Blender")
		return Reply(c, ((what = "ready") ? "Slot " n " is ready" : "Cleared slot " n))
	}
	embeds := [Embed("Blender", "The items the macro makes in turn.", COLOUR_INFO)], pictures := []
	Loop 3 {
		item := v["BlenderItem" A_Index], times := v["BlenderIndex" A_Index]
		if (item = "None" || item = "" || !BLENDER.Has(item) || !(times = "Infinite" || times > 0))
			continue
		left := Num(v["BlenderTime" A_Index]) - UnixNow()
		e := Embed("Slot " A_Index, "", BLENDER[item][2], [Field("Amount", v["BlenderAmount" A_Index]), Field("Times to make", times)
			, Field("Time left", (left > 0) ? Span(left) : "Ready")])
		e["author"] := Map("name", BLENDER[item][1], "icon_url", "attachment://" item ".png")
		embeds.Push(e), pictures.Push([item ".png", hBitmapsSBT[item]])
	}
	SendEmbeds(c, embeds, pictures.Length ? pictures : 0)
}

CmdShrine(c) {
	v := ReadSection("Shrine"), what := Arg(c, 1), n := Arg(c, 2)
	if (what ~= "i)^(ready|clear)$") {
		if !Slot(n)
			return SlotProblem(c, n, what)
		if (what = "clear")
			for key, value in Map("ShrineItem", "None", "ShrineAmount", 0, "ShrineIndex", 1)
				SetSetting(key n, value, "Shrine")
		else
			SetSetting("ShrineRot", n, "Shrine")
		SetSetting("LastShrine", 0, "Shrine")
		return Reply(c, ((what = "ready") ? "Slot " n " is ready" : "Cleared slot " n))
	}
	turn := (v["ShrineRot"] = 2) ? 2 : 1, left := Num(v["LastShrine"]) + 3600 - UnixNow()
	SendEmbeds(c, [Embed("Wind Shrine", "", COLOUR_INFO, [Field("This donation", v["ShrineItem" turn]), Field("Next donation", v["ShrineItem" (3 - turn)])
		, Field("Next one in", (left > 0) ? Span(left) : "Ready")])])
}

CmdMemoryMatch(c) {
	static games := ["Normal", "Mega", "Night", "Extreme", "Winter"]
	v := ReadSection("Collect"), what := Arg(c, 1)
	if (what ~= "i)^(enable|disable)$") {
		game := StrTitle(Arg(c, 2)), on := (what = "enable") ? 1 : 0
		if !MemoryMatchGames.Has(game)
			return Bad(c, "Say which game: ``normal``, ``mega``, ``night``, ``extreme`` or ``winter``.")
		if (v[game "MemoryMatchCheck"] = on)
			return Bad(c, game " Memory Match is already " (on ? "on" : "off") ".")
		SetSetting(game "MemoryMatchCheck", on, "Collect")
		return Reply(c, game " Memory Match " (on ? "on" : "off"))
	}
	if (what = "ignore") {
		key := ""
		for item, data in MemoryMatch
			if (item = Arg(c, 2))
				key := item
		if (key = "")
			return Bad(c, "Say which item, written as one word, e.g. " Tick(commandPrefix "mm ignore royaljelly") ".")
		data := MemoryMatch[key], now := Integer("0" v[key "MatchIgnore"]), game := StrTitle(Arg(c, 3))
		if (game = "") {
			SetSetting(key "MatchIgnore", (now > 0) ? 0 : data.games, "Collect")
			return Reply(c, data.name " will be " ((now > 0) ? "**matched**" : "**ignored**") " in every Memory Match game")
		}
		if !MemoryMatchGames.Has(game)
			return Bad(c, "The game must be left out, or be ``normal``, ``mega``, ``night``, ``extreme`` or ``winter``.")
		bit := MemoryMatchGames[game].bit
		if !(data.games & bit)
			return Bad(c, data.name " don't come up in " game " Memory Match.")
		SetSetting(key "MatchIgnore", now ^ bit, "Collect")
		return Reply(c, data.name " will be " ((now & bit) ? "**matched**" : "**ignored**") " in " game " Memory Match")
	}
	p := commandPrefix "mm "
	embeds := [Embed("Memory Match", "The games the macro plays. Change their timers with " Tick(commandPrefix "timers") ", or:", COLOUR_INFO
		, [Field(p "enable [game]", "Plays that game"), Field(p "disable [game]", "Stops playing it"), Field(p "ignore [item] (game)", "Skips or stops skipping an item")])]
	for game in games {
		if (v[game "MemoryMatchCheck"] != 1)
			continue
		bit := MemoryMatchGames[game].bit, skipped := ""
		for item, data in MemoryMatch
			if (Integer("0" v[item "MatchIgnore"]) & bit)
				skipped .= (skipped != "" ? ", " : "") data.name
		left := Num(v["Last" game "MemoryMatch"]) + MemoryMatchGames[game].cooldown - UnixNow()
		embeds.Push(Embed(game " Memory Match", "", COLOUR_INFO, [Field("Time left", (left > 0) ? Span(left) : "Ready"), Field("Ignored items", (skipped != "") ? skipped : "None", false)]))
	}
	SendEmbeds(c, embeds)
}

; =====================================================================================================================
; settings, messages and small helpers
; =====================================================================================================================

; writes a setting and tells the engine and background.ahk (numbers go in the message, text is read from the file)
SetSetting(name, value, section) {
	IniWrite value, CONFIG, section, name
	S[name] := value
	msg := 0
	if INTNUM.Has(name)
		msg := 0x5552, w := INTNUM[name], l := IsNumber(value) ? Integer(value) : 0
	else if (STRNUM.Has(name) && SECTNUM.Has(section))
		msg := 0x5553, w := STRNUM[name], l := SECTNUM[section]
	if msg {
		DetectHiddenWindows 1
		for title in [ENGINE, HELPER]
			if WinExist(title)
				try PostMessage msg, w, l
	}
	LibSettings()
}

LibSettings() {
	global webhook, bottoken, discordMode, MainChannelCheck, MainChannelID, commandPrefix
	webhook := TESTING ? TESTURL : S["webhook"]
	bottoken := TESTING ? "" : S["bottoken"]
	discordMode := TESTING ? 0 : S["discordMode"]
	MainChannelCheck := S["MainChannelCheck"], MainChannelID := S["MainChannelID"]
	commandPrefix := (S["commandPrefix"] != "") ? S["commandPrefix"] : "?"
}

IntChanged(wParam, lParam, *) {
	Critical
	if (wParam >= 1 && wParam <= INTS.Length)
		S[INTS[wParam]] := lParam, LibSettings()
	return 0
}

StrChanged(wParam, lParam, *) {
	Critical
	if (wParam >= 1 && wParam <= STRS.Length && lParam >= 1 && lParam <= SECTIONS.Length)
		S[STRS[wParam]] := IniRead(CONFIG, SECTIONS[lParam], STRS[wParam], ""), LibSettings()
	return 0
}

StatusArrived(wParam, lParam, *) {
	StatusQueue.Push(StrGet(lParam))
	return 0
}

; StatMonitor's messages for the report channel (posted after answering, so StatMonitor isn't kept waiting)
ReportChannelPost(wParam, lParam, *) {
	text := StrGet(NumGet(lParam + 2 * A_PtrSize, "UPtr"))
	channel := (StrLen(S["ReportChannelID"]) > 16) ? S["ReportChannelID"] : S["MainChannelID"]
	SetTimer(() => discord.SendMessageAPI(text, "application/json", channel), -1)
	return 0
}

HeartbeatAsk(*) {
	Critical
	DetectHiddenWindows 1
	if WinExist(WATCHDOG)
		PostMessage 0x5556, 3
	return 0
}

; the engine's answer to ?finditem. The picture is taken at once (the inventory is open now) and posted after
; answering, so the engine isn't kept waiting while Discord is slow.
ItemFound(wParam, lParam, *) {
	if (wParam = 0) {
		text := (lParam = 2) ? "The inventory couldn't be opened." : (lParam = 1) ? "That item isn't in your inventory." : "No Roblox window found."
		SetTimer(() => discord.SendEmbed(text, COLOUR_BAD), -1)
		return 0
	}
	if TESTING
		pBM := TestPicture()
	else
		GetRobloxClientPos(), pBM := Gdip_BitmapFromScreen(windowX "|" wParam "|306|97")
	SetTimer(() => (discord.SendEmbed("Found it", COLOUR_GOOD, , pBM), Gdip_DisposeImage(pBM)), -1)
	return 0
}

Leaving(*) {
	Critical
	while StatusQueue.Length
		ShowStatus(StatusQueue.RemoveAt(1))
}

ReadSection(section) {
	(v := Map()).CaseSense := 0, v.Default := ""
	try
		Loop Parse IniRead(CONFIG, section), "`n", "`r"
			if (p := InStr(A_LoopField, "="))
				v[SubStr(A_LoopField, 1, p - 1)] := SubStr(A_LoopField, p + 1)
	return v
}

LoadRules() {
	(rules := Map()).CaseSense := 0
	patterns := ""
	Loop Files A_ScriptDir "\..\navigation\patterns\*.ahk"
		patterns .= (patterns != "" ? "|" : "") "\Q" SubStr(A_LoopFileName, 1, -4) "\E"
	Loop Read A_ScriptDir "\..\data\discord_settings.txt" {
		f := StrSplit(A_LoopReadLine, "`t")
		if (f.Length >= 3 && SubStr(f[1], 1, 1) != ";")
			rules[f[1]] := {name: f[1], section: f[2], check: (f[3] = "pattern") ? "i)^(" patterns ")$" : f[3]}
	}
	return rules
}

LoadTimers() {
	timers := []
	Loop Read A_ScriptDir "\..\data\discord_timers.txt" {
		f := StrSplit(A_LoopReadLine, "`t")
		if (f.Length >= 5 && SubStr(f[1], 1, 1) != ";")
			timers.Push({group: f[1], name: f[2], shown: f[3], cooldown: Integer(f[4]), typed: f[5]})
	}
	return timers
}

BlenderItems() {                        ; item -> [shown name, colour]
	(items := Map()).CaseSense := 0
	for row in StrSplit("BlueExtract,Blue Extract,2703225|RedExtract,Red Extract,12660528|Enzymes,Enzymes,16777128|Oil,Oil,16772734"
		. "|Glue,Glue,14781168|TropicalDrink,Tropical Drink,8378097|Gumdrops,Gumdrops,4971941|MoonCharms,Moon Charms,15722894"
		. "|Glitter,Glitter,13362402|StarJelly,Star Jelly,11007723|PurplePotion,Purple Potion,9863113|SoftWax,Soft Wax,16576184"
		. "|HardWax,Hard Wax,15627080|SwirledWax,Swirled Wax,13949760|CausticWax,Caustic Wax,5755492|FieldDice,Field Dice,4614805"
		. "|SmoothDice,Smooth Dice,10803162|LoadedDice,Loaded Dice,13067288|SuperSmoothie,Super Smoothie,9688209|Turpentine,Turpentine,11238717", "|")
		f := StrSplit(row, ","), items[f[1]] := [f[2], Integer(f[3])]
	return items
}

Picture(key) {                          ; decoded once, kept for later messages
	static made := Map()
	if !made.Has(key)
		made[key] := Gdip_BitmapFromBase64(StatusPictures[key][1])
	return made[key]
}

TestPicture() {
	pBM := Gdip_CreateBitmap(64, 36), G := Gdip_GraphicsFromImage(pBM)
	Gdip_GraphicsClear(G, 0xff336699), Gdip_DeleteGraphics(G)
	return pBM
}

TestError(e, mode) {
	try FileAppend FormatTime(, "HH:mm:ss") " " e.Message " | " e.What " | line " e.Line "`n", "errors.txt"
	return (mode = "Return") ? -1 : 1
}

; "h:m:s", "m:s" or "s" -> seconds (at most a day), or -1
Seconds(text) {
	parts := StrSplit(text, ":")
	if (text = "" || parts.Length > 3)
		return -1
	total := 0
	for part in parts {
		if !(part ~= "^\d{1,5}$")
			return -1
		total := total * 60 + part
	}
	return (total <= 86400) ? total : -1
}

BadTime(c, text) => Bad(c, Tick(text = "" ? "<blank>" : text) " is not a time. Write it as ``h:m:s``, at most 24 hours.")

Span(secs) {                            ; 93784 -> "1d 2h 3m 4s"
	secs := Max(0, Round(secs)), out := ""
	if (secs >= 86400)
		out .= secs // 86400 "d "
	if (secs >= 3600)
		out .= Mod(secs // 3600, 24) "h "
	if (secs >= 60)
		out .= Mod(secs // 60, 60) "m "
	return out Mod(secs, 60) "s"
}

Places(list) {                          ; name -> its place in the list
	(m := Map()).CaseSense := 0
	for i, name in list
		m[name] := i
	return m
}



Num(x) => IsNumber(x) ? x + 0 : 0
Stamp() => FormatTime(A_NowUTC, "yyyy-MM-ddTHH:mm:ssZ")
