; ============================================================================
;  Waggle Engine background reader (background.ahk)
;  Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
;
;  Written for Waggle Hub. While the engine runs, this script looks at the
;  game once a second and tells the engine what it sees:
;    - the character died                     0x5555 item 1, and "You Died"
;    - backpack percent, now and averaged     0x5555 items 4 and 5
;    - a guiding star boost in the boost bar  0x5555 item 6
;    - pop star: held / in use                0x5555 items 7 and 8
;    - night has started                      0x5552 item 368, "Detected: Night"
;    - a guiding star in a field (announce)   text message 1 with the field name
;  and it keeps two clocks: the daily reconnect and the balloon reminder.
;
;  Compared with the reader the engine started with:
;   - no Roblox window (closed, minimised, reconnecting) means no screen
;     checks: before, it searched the desktop for the death screen;
;   - one check failing never stops the others (each runs on its own);
;   - the backpack is read from the Pollen numbers; if they can't be read,
;     the last good number is kept for 10 s, then the bar colour is used,
;     and 0 % when neither can be read (as before; an empty bar has no colour);
;   - night needs five steady seconds of night and is cleared by any day
;     picture, so one dark frame can't start a night;
;   - only the settings this script uses are taken from the engine's
;     setting messages (before, any setting, the webhook included, could be
;     loaded into this script);
;   - a reconnect interval of 0 or empty no longer causes an error.
;
;  Started by the engine with 12 arguments (unused ones are 0):
;   3 StingerCheck, 5 AnnounceGuidingStar, 6 ReconnectInterval, 7 ReconnectHour,
;   8 ReconnectMin, 9 EmergencyBalloonPingCheck, 10 ConvertBalloon,
;   11 NightMemoryMatchCheck
; ============================================================================

#Requires AutoHotkey v2.0
#SingleInstance Force
#NoTrayIcon

#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "vision\Gdip_ImageSearch.ahk"
#Include "roblox\Roblox.ahk"
#Include "vision\WaggleOcr.ahk"
#Include "utilities\ErrorHandling.ahk"
#Include "utilities\WaggleShared.ahk"   ; UnixNow, IntNames, StrNames

SetWorkingDir A_ScriptDir "\.."
CoordMode "Pixel", "Screen"
DetectHiddenWindows True

if (A_Args.Length < 11) {
	MsgBox "This part of Waggle Hub is started by the engine. Start the macro from Waggle Hub instead.", "Waggle Hub", 0x40
	ExitApp
}

; ---------------------------------------------------------------------------
;  settings and what the engine tells us
; ---------------------------------------------------------------------------
global Cfg := Map(
	"StingerCheck",              A_Args[3],
	"AnnounceGuidingStar",       A_Args[5],
	"ReconnectInterval",         A_Args[6],
	"ReconnectHour",             A_Args[7],
	"ReconnectMin",              A_Args[8],
	"EmergencyBalloonPingCheck", A_Args[9],
	"ConvertBalloon",            A_Args[10],
	"NightMemoryMatchCheck",     A_Args[11],
	"MacroState",                2)
global Clock := Map("resetTime", UnixNow(), "LastConvertBalloon", UnixNow())  ; set by the engine (0x5554)
global Activity := 0                ; what the engine is doing (0x5555); 1 = gathering
global Win := { ok: False, x: 0, y: 0, w: 0, h: 0, top: 0 }

global bitmaps := Map()
bitmaps.CaseSense := 0
pToken := Gdip_Startup()
#Include "%A_ScriptDir%\..\assets\images\offset\bitmaps.ahk"
#Include "%A_ScriptDir%\..\assets\images\night\bitmaps.ahk"

OnExit((*) => ProcessClose(ProcessExist()))      ; leave at once, the engine may be closing everything
OnMessage(0x5552, IntSettingChanged, 255)
OnMessage(0x5553, TextSettingChanged, 255)
OnMessage(0x5554, ClockChanged, 255)
OnMessage(0x5555, ActivityChanged, 255)
OnMessage(0x5556, HeartbeatAsked)

SetTimer Tick, 1000
return

; ---------------------------------------------------------------------------
;  once a second
; ---------------------------------------------------------------------------
Tick() {
	ReadWindow()
	if Win.ok {
		for check in [CheckDeath, CheckFieldStar, CheckPopStar, CheckNight, CheckBackpack, CheckGuidingStarField]
			try check()
	}
	for check in [CheckDailyReconnect, CheckBalloonReminder]
		try check()
}

ReadWindow() {
	global windowX, windowY, windowWidth, windowHeight
	Win.ok := False
	hwnd := GetRobloxHWND()
	if (!hwnd || WinGetMinMax("ahk_id " hwnd) = -1)
		return
	if !GetRobloxClientPos(hwnd) || windowWidth < 200 || windowHeight < 200
		return
	Win.x := windowX, Win.y := windowY, Win.w := windowWidth, Win.h := windowHeight
	Win.top := GetYOffset(hwnd)
	Win.ok := True
}

; ---------------------------------------------------------------------------
;  the checks
; ---------------------------------------------------------------------------
CheckDeath() {
	static reported := 0
	if (UnixNow() - Clock["resetTime"] <= 20 || UnixNow() - reported <= 10)
		return
	if SeeImage("died.png", Win.x + Win.w // 2, Win.y + Win.h // 2, Win.x + Win.w, Win.y + Win.h) {
		reported := UnixNow()
		ToEngine(0x5555, 1, 1)
		Say("You Died")
	}
}

; the guiding star boost icon in the boost bar, while gathering
CheckFieldStar() {
	static active := False, misses := 0
	if SeeImage("boostguidingstar.png", Win.x, Win.y + Win.top + 30, Win.x + Win.w, Win.y + Win.top + 90) {
		misses := 0
		if (!active && Activity = 1) {
			active := True
			ToEngine(0x5555, 6, 1)
			Say("Detected: Guiding Star Active")
		}
	} else if (active && ++misses >= 5) {
		active := False, misses := 0
		ToEngine(0x5555, 6, 0)
	}
}

; the pop star counter shows while a pop star is held and hides while it is in use
CheckPopStar() {
	static held := False, inUse := False
	counter := SeeImage("popstar_counter.png", Win.x + Win.w // 2 - 275, Win.y + 3 * Win.h // 4, Win.x + Win.w // 2 + 275, Win.y + Win.h, 30)
	if counter {
		if !held
			held := True, ToEngine(0x5555, 7, 1)
		if inUse {
			inUse := False
			ToEngine(0x5555, 8, 0), ToScript("StatMonitor", 0x5556, 1, 0)
		}
	} else if (held && !inUse && Activity = 1) {
		inUse := True
		ToEngine(0x5555, 8, 1), ToScript("StatMonitor", 0x5556, 1, 1)
	}
}

; night: five steady seconds of night pictures, cleared by any day picture; told once per 5 minutes
CheckNight() {
	static steady := 0, told := 0
	if !(Cfg["StingerCheck"] || Cfg["NightMemoryMatchCheck"])
		return
	if SeeBitmaps("day")
		steady := 0
	else if SeeBitmaps("night")
		steady += 1
	else
		steady := Max(0, steady - 1)
	if (steady >= 5 && (UnixNow() - told > 300 || UnixNow() < told)) {
		told := UnixNow(), steady := 0
		ToEngine(0x5552, 368, 1)
		Say("Detected: Night")
	}
}

; backpack: the number now (item 4) and a 6-second average (item 5); the average also goes to StatMonitor every 6 s
CheckBackpack() {
	static last := 0, lastSent := "", samples := [], lastAvg := "", n := 0
	pct := WaggleBackpackFromText()
	if (pct < 0)
		pct := BackpackFromColour()
	if (pct < 0)                            ; numbers unreadable for over 10 s and no bar colour (an empty bar has
		pct := 0                            ; none): 0, as the old reader did. Keeping the last number here left a
	last := pct                             ; stale 29% after converting and set off a false "no Make Honey" reset.
	if (pct != lastSent)
		ToEngine(0x5555, 4, pct), lastSent := pct

	samples.Push(pct)
	if (samples.Length > 6)
		samples.RemoveAt(1)
	total := 0
	for v in samples
		total += v
	avg := Round(total / samples.Length)
	if (Mod(n++, 6) = 0)
		ToScript("StatMonitor", 0x5557, avg, 60 * A_Min + A_Sec)
	if (avg != lastAvg)
		ToEngine(0x5555, 5, avg), lastAvg := avg
}

; when the guiding star appears in a field, name the field (only if announcing is on)
CheckGuidingStarField() {
	static told := 0
	static fields := ["PineTree", "Stump", "Bamboo", "BlueFlower", "MountainTop", "Cactus", "Coconut", "Pineapple", "Spider"
		, "Pumpkin", "Dandelion", "Sunflower", "Clover", "Pepper", "Rose", "Strawberry", "Mushroom"]
	if (!Cfg["AnnounceGuidingStar"] || UnixNow() - told < 10)
		return
	x1 := Win.x + Win.w // 2, y1 := Win.y + Win.h // 2, x2 := Win.x + Win.w, y2 := Win.y + Win.h
	if !(SeeImage("guiding_star_icon1.png", x1, y1, x2, y2) || SeeImage("guiding_star_icon2.png", x1, y1, x2, y2))
		return
	for field in fields
		if SeeImage("guiding_star_" field ".png", x1, y1, x2, y2) {
			if EngineWindow() {
				Say(field, 1)
				told := UnixNow()
			}
			return
		}
}

; reconnect every <interval> hours from <hour>:<minute> UTC
CheckDailyReconnect() {
	static done := 0
	every := Cfg["ReconnectInterval"], hour := Cfg["ReconnectHour"], minute := Cfg["ReconnectMin"]
	if (!IsNumber(every) || every < 1 || !IsNumber(hour) || !IsNumber(minute) || Cfg["MacroState"] != 2 || UnixNow() - done < 60)
		return
	nowHour := Integer(FormatTime(A_NowUTC, "HH")), nowMin := Integer(FormatTime(A_NowUTC, "mm"))
	if (nowMin = Integer(minute) && Mod(nowHour - Integer(hour) + 24, Integer(every)) = 0 && EngineWindow()) {
		done := UnixNow()
		Say("Closing: Roblox, Daily Reconnect")
		ToEngine(0x5557, 60, 0)
	}
}

; a reminder when the balloon was not converted for 45 to 60 minutes
CheckBalloonReminder() {
	static told := 0
	if (Cfg["EmergencyBalloonPingCheck"] != 1 || Cfg["ConvertBalloon"] = "Never" || UnixNow() - told <= 60)
		return
	since := UnixNow() - Clock["LastConvertBalloon"]
	if (since > 2700 && since < 3600 && EngineWindow()) {
		Say("Detected: No Balloon Convert in " since // 60 "m " Format("{:02}", Mod(since, 60)) "s")
		told := UnixNow()
	}
}

; ---------------------------------------------------------------------------
;  backpack colour (used only when the Pollen numbers can't be read)
;  The bar starts green (red channel about 65) and turns red (about 240) when
;  full; the red channel follows red = 65 + 5p + 170p^2 for p = 0..1, so p is
;  the root of that. A pixel that isn't bar-coloured gives -1.
; ---------------------------------------------------------------------------
BackpackFromColour() {
	c := PixelGetColor(Win.x + Win.w // 2 + 62, Win.y + Win.top + 6)
	r := (c >> 16) & 0xFF, g := (c >> 8) & 0xFF, b := c & 0xFF
	if (r < 0x3C || b > 0x90 || r + g < 224 || r + g > 336)
		return -1
	p := (Sqrt(25 + 680 * Max(0, r - 65)) - 5) / 340
	return Min(100, Max(0, Round(p * 20) * 5))
}

; Backpack percent from the Pollen box text, or -1 when it can't be read.
; The text needs a margin around it: Windows' text reader missed "0/148,430,537" when it touched the picture's edge
; (2026-12-17: 4 of 8 reads empty without the margin, 1 of 8 with it). A failed read keeps the last good number for
; up to 10 s.
WaggleBackpackFromText() {
	static last := -1, lastTick := 0
	pct := -1
	try {
		pBM := Gdip_BitmapFromScreen(Win.x + Win.w // 2 + 55 "|" Win.y + Win.top + 4 "|300|28")
		pPad := Gdip_CreateBitmap(340, 68), G := Gdip_GraphicsFromImage(pPad)
		Gdip_GraphicsClear(G, 0xff808080), Gdip_DrawImage(G, pBM, 20, 20, 300, 28), Gdip_DeleteGraphics(G)
		t := WagOcrBitmap(pPad, 2)
		Gdip_DisposeImage(pBM), Gdip_DisposeImage(pPad)
		if RegExMatch(StrReplace(t, " "), "([\d,.']+)/([\d,.']+)", &m) {
			have := RegExReplace(m[1], "[^\d]"), cap := RegExReplace(m[2], "[^\d]")
			if (have != "" && cap != "" && cap >= 1000)
				pct := Min(100, Round(100 * have / cap))
		}
	}
	if (pct >= 0)
		last := pct, lastTick := A_TickCount
	else if (last >= 0 && A_TickCount - lastTick < 10000)
		pct := last
	return pct
}

; ---------------------------------------------------------------------------
;  looking at the screen
; ---------------------------------------------------------------------------
SeeImage(file, x1, y1, x2, y2, shades := 50) {
	try return ImageSearch(&fx, &fy, x1, y1, x2, y2, "*" shades " assets\images\" file) = 1
	return False
}

; any of a set of small pictures (bitmaps["day"] or bitmaps["night"]) in the lower half of the game
SeeBitmaps(set) {
	pShot := Gdip_BitmapFromScreen(Win.x "|" Win.y + Win.h // 2 "|" Win.w "|" Win.h // 2)
	found := False
	for , pNeedle in bitmaps[set]
		if (Gdip_ImageSearch(pShot, pNeedle, , , , , , 4) = 1) {
			found := True
			break
		}
	Gdip_DisposeImage(pShot)
	return found
}

; ---------------------------------------------------------------------------
;  messages
; ---------------------------------------------------------------------------
EngineWindow() => WinExist("waggle_engine ahk_class AutoHotkey")

ToEngine(msg, wParam, lParam) {
	if (hwnd := EngineWindow())
		try PostMessage msg, wParam, lParam, , "ahk_id " hwnd
}

ToScript(name, msg, wParam, lParam) {
	if (hwnd := WinExist(name ".ahk ahk_class AutoHotkey"))
		try PostMessage msg, wParam, lParam, , "ahk_id " hwnd
}

; a text message to the engine (WM_COPYDATA): "Kind: text" becomes a status line
Say(text, kind := 0) {
	if !(hwnd := EngineWindow())
		return
	data := Buffer(3 * A_PtrSize, 0)
	NumPut("Ptr", (StrLen(text) + 1) * 2, "Ptr", StrPtr(text), data, A_PtrSize)
	try SendMessage 0x004A, kind, data, , "ahk_id " hwnd
}

HeartbeatAsked(*) {
	ToScript("Heartbeat", 0x5556, 2, 0)
	return 0
}

; a number setting changed (0x5552): only the ones this script uses are kept
IntSettingChanged(wParam, lParam, *) {
	Critical
	name := SettingName("int", wParam)
	if Cfg.Has(name)
		Cfg[name] := lParam
	return 0
}

; a text setting changed (0x5553): read it from the settings file, only if this script uses it
TextSettingChanged(wParam, lParam, *) {
	Critical
	static sections := ["Boost", "Collect", "Gather", "Planters", "Quests", "Settings", "Status", "Blender", "Shrine"]
	name := SettingName("str", wParam)
	if (Cfg.Has(name) && lParam >= 1 && lParam <= sections.Length)
		try Cfg[name] := IniRead("settings\wh_config.ini", sections[lParam], name)
	return 0
}

; 0x5554: 1 = the character was reset, 4 = stinger setting, 6 = balloon converted, 7 = night memory match setting
ClockChanged(wParam, lParam, *) {
	Critical
	if (wParam = 1)
		Clock["resetTime"] := lParam
	else if (wParam = 4)
		Cfg["StingerCheck"] := lParam
	else if (wParam = 6)
		Clock["LastConvertBalloon"] := lParam
	else if (wParam = 7)
		Cfg["NightMemoryMatchCheck"] := lParam
	return 0
}

ActivityChanged(wParam, *) {
	global Activity := wParam
	return 0
}

; the engine's setting numbers (the shared lists in lib\data\enum)
SettingName(kind, number) {
	static ints := IntNames(), strs := StrNames()
	list := (kind = "int") ? ints : strs
	return (number >= 1 && number <= list.Length) ? list[number] : ""
}

