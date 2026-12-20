; ============================================================================
;  Waggle Hub stat monitor (StatMonitor.ahk)
;  Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
;
;  Written for Waggle Hub. While the macro runs it:
;    - reads the buff bar every 6 seconds (WaggleBuffs.ahk),
;    - reads your honey once a minute (Windows text recognition),
;    - keeps the hub's honey numbers and honey_history.csv up to date,
;    - posts the hourly report picture to Discord (drawn by WaggleReport.ahk)
;      on the hour, when Discord is set up.
;
;  Started by the engine:  StatMonitor.ahk <version>
;  Test report (hub):      StatMonitor.ahk <version> test-report
;    reads the game for a minute, posts one report marked "Test", exits.
;  Preview (developers):   StatMonitor.ahk <version> preview <file.png>
;    draws a report from sample data into a picture; nothing is posted.
;  With the environment variable WAGGLE_TEST_URL set, uploads go to that address
;  instead of Discord, and nothing is written to the settings or bot files.
;
;  Messages from the engine and background.ahk:
;    0x5554  what the macro does (wParam 0 other, 1 gathering, 2 converting; lParam second of the hour)
;    0x5555  a counter goes up (wParam 1 bosses, 2 vicious, 3 bugs, 4 planters, 5 quests, 6 disconnects; lParam amount)
;    0x5556  pop star in use (wParam 1; lParam 0 or 1)
;    0x5557  backpack percent (wParam percent; lParam second of the hour)
;
;  Compared with the monitor the engine started with:
;   - honey is read from a few clean pictures and a reading only counts when
;     two of them agree (before: up to 50 reads a minute);
;   - honey readings are kept with their time, so the hour and 12-hour
;     graphs come from real times, and a missed minute is filled from the
;     readings around it;
;   - the hourly report also goes out when the minute :00 was missed (PC
;     busy), but never twice in one hour;
;   - a failed upload is told once on Discord in plain words, and every
;     upload is counted in settings\waggle_bot.ini for the report's bot panel;
;   - no tray icon and no dialogs: a missing text reader just means no
;     honey graph, and the session message says so.
; ============================================================================

#Requires AutoHotkey v2.0
#SingleInstance Force
#NoTrayIcon
#Warn VarUnset, Off

#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "vision\Gdip_ImageSearch.ahk"
#Include "roblox\Roblox.ahk"
#Include "vision\WaggleOcr.ahk"
#Include "communication\Discord.ahk"
#Include "utilities\WaggleShared.ahk"   ; UnixNow, IntNames, StrNames

SetWorkingDir A_ScriptDir "\.."

global version := "3.0"
global CONFIG := "settings\wh_config.ini", BOTFILE := "settings\waggle_bot.ini"
global TESTURL := EnvGet("WAGGLE_TEST_URL")
if (TESTURL != "")
	BOTFILE := A_Temp "\waggle_bot_test.ini"
global pToken := Gdip_Startup()

; pictures: buff tiles and digits for reading, icons for the report
global bitmaps := Map(), buff_bitmaps := Map(), buff_characters := Map()
bitmaps.CaseSense := 0, buff_bitmaps.CaseSense := 0
#Include "%A_ScriptDir%\..\assets\images\offset\bitmaps.ahk"
#Include "%A_ScriptDir%\..\assets\images\statmonitor\bitmaps.ahk"
#Include "%A_ScriptDir%\WaggleBuffs.ahk"
#Include "%A_ScriptDir%\WaggleReport.ahk"

; ---------------------------------------------------------------------------
;  what is collected
; ---------------------------------------------------------------------------
global Honey := []                    ; [unix seconds, honey] readings, last 12 hours
global StartHoney := 0, StartTime := A_Now
global Buffs := Map()                 ; buff -> Map(slot 1..600 of the hour -> value)
Buffs.CaseSense := 0
for name in WagBuffNames()
	Buffs[name] := Map()
global Activity := Map()             ; second of the hour -> 0 other, 1 gathering, 2 converting
global Bag := Map()                   ; second of the hour -> backpack percent
global Early := Map("activity", Map(), "bag", Map())   ; messages from the next hour that came before the hour switch
global Counters := [["Total Boss Kills", 0], ["Total Vic Kills", 0], ["Total Bug Kills", 0], ["Total Planters", 0], ["Quests Done", 0], ["Disconnects", 0]]
global CountersBefore := [0, 0, 0, 0, 0, 0]
global Hourly := { reports: 0, lastEarned: 0, lastAverage: 0 }
global TextReader := WagTextReaderReady()

OnMessage(0x5554, ActivityMsg, 255)
OnMessage(0x5555, CounterMsg, 255)
OnMessage(0x5556, AbilityMsg, 255)
OnMessage(0x5557, BagMsg, 255)

; ---------------------------------------------------------------------------
;  start
; ---------------------------------------------------------------------------
StartHoney := ReadHoney(True)
StartTime := A_Now
Activity[60 * A_Min + A_Sec] := 0

if (A_Args.Length >= 3 && A_Args[2] = "preview") {
	Preview(A_Args[3])
	ExitApp
}
if (A_Args.Length >= 2 && A_Args[2] = "test-report") {
	TestReport()
	ExitApp
}
SessionMessage()

hour := A_YYYY A_MM A_DD A_Hour, honeyMinute := ""
Loop {
	Sleep 6100 - Mod(A_Sec * 1000 + A_MSec, 6000)          ; just after every 6-second mark of the clock
	ReadBuffsNow()                                          ; (the reading at :00 is the last one of the hour that ended)
	if (honeyMinute != A_Hour A_Min)
		honeyMinute := A_Hour A_Min, ReadHoney()
	if (A_YYYY A_MM A_DD A_Hour != hour) {                  ; a new hour (also when :00 itself was missed)
		ended := hour "0000", hour := A_YYYY A_MM A_DD A_Hour
		if DiscordReady()
			SendReport(False, ended)
		NewHour()
	}
}

; a test report: one minute of buffs and honey, one report, then exit (nobody watches it, so no dialogs)
TestReport() {
	global StartHoney
	OnError((e, *) => (WagBot("LastError", "Test report: " e.Message " (line " e.Line ")"), ExitApp(1)))
	if (TESTURL = "")                                   ; the game must be in front to be read
		try WinActivate("ahk_id " GetRobloxHWND()), Sleep(800)
	Loop 3
		if (StartHoney || (StartHoney := ReadHoney(True)))
			break
	Loop 10
		ReadBuffsNow(), Sleep(6000)
	Loop 3
		if ReadHoney()
			break
	SendReport(True, FormatTime(A_Now, "yyyyMMddHH") "0000")
}

; ---------------------------------------------------------------------------
;  reading the game
; ---------------------------------------------------------------------------
GameArea(&x, &y, &w, &h, &top) {
	global windowX, windowY, windowWidth, windowHeight
	hwnd := GetRobloxHWND()
	if !hwnd || !GetRobloxClientPos(hwnd) || windowHeight < 500
		return False
	x := windowX, y := windowY, w := windowWidth, h := windowHeight, top := GetYOffset(hwnd)
	return True
}

SlotNow() => ((s := (60 * A_Min + A_Sec) // 6) = 0) ? 600 : s

ReadBuffsNow() {
	slot := SlotNow()
	if !GameArea(&x, &y, &w, &h, &top) {
		for name, series in Buffs
			if (name != "popstar")
				series[slot] := 0
		return
	}
	pStrip := Gdip_BitmapFromScreen(x "|" y + top + 30 "|" w "|50")
	try {
		for name, value in WagReadBuffs(pStrip, w)
			if (name != "popstar")                   ; pop star comes from background.ahk
				Buffs[name][slot] := value
	}
	Gdip_DisposeImage(pStrip)
}

; honey from the counter at the top of the game; 0 when it can't be read
ReadHoney(first := False) {
	global StartHoney
	if !TextReader || !GameArea(&x, &y, &w, &h, &top)
		return 0
	pBox := Gdip_BitmapFromScreen(x + w // 2 - 241 "|" y + top "|140|36")
	value := HoneyFromPicture(pBox)
	Gdip_DisposeImage(pBox)
	if !value || !Plausible(value)
		return 0
	Honey.Push([UnixNow(), value])
	while (Honey.Length && UnixNow() - Honey[1][1] > 12 * 3600 + 600)
		Honey.RemoveAt(1)
	if (!StartHoney && !first)
		StartHoney := value                          ; the first reading failed: count from the first good one
	if (!first && TESTURL = "")
		HubNumbers(value)
	return value
}

; reads the honey number at 8 stretched sizes with extra contrast (the sizes Windows' text reader read best in tests
; on saved game pictures); a value counts when at least two reads agree, the most agreed (then the larger) wins
HoneyFromPicture(pBox) {
	static contrast := Gdip_CreateEffect(5, -80, 30)
	static sizes := [[320, 72], [380, 72], [440, 72], [500, 72], [260, 40], [260, 56], [320, 56], [260, 72]]
	votes := Map()
	for size in sizes {
		p := Gdip_ResizeBitmap(pBox, size[1], size[2], 0)
		Gdip_BitmapApplyEffect(p, contrast)
		text := WagOcrBitmap(p, 1)
		Gdip_DisposeImage(p)
		digits := RegExReplace(StrReplace(StrReplace(StrReplace(StrReplace(StrReplace(text, "o", "0"), "O", "0"), "l", "1"), "i", "1"), "a", "4"), "[^\d]")
		if (StrLen(digits) >= 1 && StrLen(digits) <= 18)
			votes[digits] := (votes.Has(digits) ? votes[digits] : 0) + 1
	}
	best := 0, bestVotes := 1
	for digits, n in votes
		if (n > bestVotes || (n = bestVotes && n >= 2 && Number(digits) > best))
			best := Number(digits), bestVotes := n
	return best
}

; the numbers Waggle Hub shows, and one line every 5 minutes in honey_history.csv
HubNumbers(current) {
	static lastLine := 0
	secs := Max(DateDiff(A_Now, StartTime, "Seconds"), 1), made := current - StartHoney
	try IniWrite FormatHoney(made), CONFIG, "Status", "SessionTotalHoney"
	try IniWrite FormatHoney(made * 3600 / secs), CONFIG, "Status", "HoneyAverage"
	try IniWrite Round(made), CONFIG, "Status", "WaggleSessionHoney"
	try IniWrite Round(made * 3600 / secs), CONFIG, "Status", "WaggleHoneyPerHour"
	try IniWrite Round(current), CONFIG, "Status", "WaggleCurrentHoney"
	if (!lastLine || A_TickCount - lastLine >= 290000) {
		lastLine := A_TickCount
		try FileAppend FormatTime(, "yyyy-MM-dd HH:mm") "," Round(current) "`n", "settings\honey_history.csv"
	}
}

; a reading more than 8 times above or below the last one is taken only when it comes three minutes running
; (one misread digit group can't move the numbers, but spending honey on bees is followed)
Plausible(value) {
	static jump := 0, seen := 0
	if !Honey.Length
		return True
	last := Honey[Honey.Length][2]
	if (value <= last * 8 && value >= last / 8)
		return (seen := 0, True)
	if (jump && value <= jump * 1.5 && value >= jump / 1.5)
		seen++
	else
		jump := value, seen := 1
	return (seen >= 3) ? (seen := 0, True) : False
}

WagTextReaderReady() {
	try {
		WagOcrFactory("Windows.Media.Ocr.OcrEngine", "{5BFFA85A-3384-3540-9940-699120D428A8}")
		return True
	}
	return False
}

; ---------------------------------------------------------------------------
;  messages
; ---------------------------------------------------------------------------
ActivityMsg(status, second, *) => InOrder(Activity, Early["activity"], second, status)
BagMsg(percent, second, *) => InOrder(Bag, Early["bag"], second, percent)

; adds a reading at a second of the hour. An older one arriving late is ignored; one from the next hour (the hour
; switch runs up to 6 s after :00) is kept for it.
InOrder(series, early, second, value) {
	for s in series
		if (second < s) {
			if (s - second > 1800)
				early[second] := value
			return 0
		}
	series[second] := value
	return 0
}
CounterMsg(which, amount, *) {
	if (which >= 1 && which <= Counters.Length)
		Counters[which][2] += amount
	return 0
}
AbilityMsg(which, value, *) {
	if (which = 1)
		Buffs["popstar"][SlotNow()] := value
	return 0
}

; ---------------------------------------------------------------------------
;  the hourly report
; ---------------------------------------------------------------------------
SendReport(test, hourStart) {
	d := ReportData(test, hourStart)
	pReport := WaggleRenderReport(d)
	line := "**" d["range"] "**  \u00B7  " d["window"] "  \u00B7  **" d["honey_earned_F"] "** honey"
	payload := '{"embeds": [{"title": "\u2B22  ' (test ? "Test report" : "Hourly report") '", "description": "' line '", '
		. '"color": "16103739", "footer": {"text": "Waggle Hub \u00B7 Honey analytics"}, '
		. '"timestamp": "' FormatTime(A_NowUTC, "yyyy-MM-ddTHH:mm:ssZ") '", "image": {"url": "attachment://file.png"}}]}'
	status := 0, problem := "", ms := 0
	try {
		discord.CreateFormData(&body, &contentType, [Map("name", "payload_json", "content-type", "application/json", "content", payload)
			, Map("name", "files[0]", "filename", "file.png", "content-type", "image/png", "pBitmap", pReport)])
		status := PostToDiscord(body, contentType, &ms)
		if (status < 200 || status >= 300)
			problem := status ? "Discord answered HTTP " status : "no connection to Discord"
	} catch as e
		problem := e.Message
	Gdip_DisposeImage(pReport)
	WagBotCount(problem = "", problem, ms)
	if (problem != "")
		ToStatus('{"embeds": [{"title": "\u2B22  Report problem", "description": "The hourly report could not be posted: '
			. discord.Esc(problem) '", "color": "15759493", "footer": {"text": "Waggle Hub \u00B7 Problem"}, "timestamp": "'
			. FormatTime(A_NowUTC, "yyyy-MM-ddTHH:mm:ssZ") '"}]}')
}

; posts to the webhook, or with the bot to the report channel (main channel if none); returns the HTTP status
PostToDiscord(body, contentType, &ms) {
	mode := (TESTURL != "") ? 0 : IniRead(CONFIG, "Status", "discordMode", 0)
	if (TESTURL != "")
		url := TESTURL
	else if (mode = 1) {
		channel := IniRead(CONFIG, "Status", "ReportChannelID", "")
		if (StrLen(channel) < 17)
			channel := IniRead(CONFIG, "Status", "MainChannelID", "")
		url := "https://discord.com/api/v10/channels/" channel "/messages"
	} else
		url := IniRead(CONFIG, "Status", "webhook", "")
	web := ComObject("WinHttp.WinHttpRequest.5.1")
	web.Option[9] := 2720
	web.Open("POST", url, False)
	if (mode = 1) {
		web.SetRequestHeader("User-Agent", "DiscordBot (AHK, " A_AhkVersion ")")
		web.SetRequestHeader("Authorization", "Bot " IniRead(CONFIG, "Status", "bottoken", ""))
	}
	web.SetRequestHeader("Content-Type", contentType)
	web.SetTimeouts(0, 60000, 120000, 30000)
	t := A_TickCount
	web.Send(body)
	ms := A_TickCount - t
	return web.Status
}

; the same rule the hub uses: a webhook that looks right, or a bot with a report or main channel
DiscordReady() {
	cfg(k, d := "") => IniRead(CONFIG, "Status", k, d)
	if !cfg("discordCheck", 0)
		return False
	if (cfg("discordMode", 0) = 0)
		return RegExMatch(cfg("webhook"), "i)^https:\/\/(canary\.|ptb\.)?(discord|discordapp)\.com\/api\/webhooks\/(\d+)\/([a-z0-9_-]+)$")
	return cfg("ReportChannelCheck", 0) = 1 && (cfg("ReportChannelID") != "" || cfg("MainChannelID") != "")
}

; everything the report picture shows (keys as WaggleRenderReport reads them).
; hourStart: the hour covered: the one that just ended, or (test report) the current one so far
ReportData(test, hourStart) {
	d := Map()
	full := !test
	upTo := full ? 3600 : Max(DateDiff(A_Now, hourStart, "Seconds"), 1)   ; seconds of the hour that have data
	minutes := Max(Min(Ceil(upTo / 60), 60), 1)

	times := [], t := hourStart
	Loop 7
		times.Push(FormatTime(t, "HH:mm")), t := DateAdd(t, 10, "Minutes")
	times12 := [], t := DateAdd(A_Now, -12, "Hours")
	Loop 7
		times12.Push(FormatTime(t, "HH:mm")), t := DateAdd(t, 2, "Hours")
	d["times"] := times, d["times_12h"] := times12
	d["range"] := times[1] " – " (full ? times[7] : FormatTime(A_Now, "HH:mm"))
	d["window"] := full ? "last 60 minutes" : "this hour so far", d["test"] := test, d["total"] := 60
	d["date"] := FormatTime(A_Now, "d MMMM yyyy")

	; honey: one value per minute of the hour, from the timed readings (gaps filled in between)
	startUnix := DateDiff(hourStart, "19700101000000", "Seconds") - TimeZoneSeconds()
	perMinute := HoneyByMinute(startUnix)
	rate := [], peak := 0
	Loop minutes
		rate.Push(r := Max((perMinute[A_Index + 1] - perMinute[A_Index]) / 60, 0)), peak := Max(peak, r)
	d["rate_vals"] := rate, d["peak_rate_F"] := FormatHoney(peak), d["rate_hi"] := peak ? peak * 1.12 : 1000

	; backpack: the average of each minute (the last value carries over a quiet minute)
	bagVals := [], last := 0
	Loop minutes {
		sum := 0, n := 0, m := A_Index - 1
		for s, pct in Bag
			if (s // 60 = m || (m = 59 && s >= 3600))
				sum += pct, n++
		bagVals.Push(last := n ? sum / n : last)
	}
	d["bag_vals"] := bagVals

	; 12 hours of honey, one point every 4 minutes
	h12 := [], lo := "", hi := ""
	nowU := UnixNow()
	Loop 181 {
		at := nowU - (181 - A_Index) * 240
		if ((v := HoneyAt(at)) != "")
			h12.Push(v), lo := (lo = "" || v < lo) ? v : lo, hi := (hi = "" || v > hi) ? v : hi
	}
	if (h12.Length < 2)
		h12 := [0, 0], lo := 0, hi := 1000
	d["h12_vals"] := h12, d["h12_lo"] := lo, d["h12_hi"] := (hi > lo) ? hi : lo + 1000

	; what the macro did: segments and time per kind
	segs := [], spent := Map(0, 0, 1, 0, 2, 0), keys := []
	for s in Activity
		keys.Push(s)
	for i, s in keys {
		e := (i < keys.Length) ? keys[i + 1] : upTo
		if (s < upTo)
			segs.Push([s, Min(e, upTo), Activity[s]]), spent[Activity[s]] += Max(Min(e, upTo) - s, 0)
	}
	d["segments"] := segs
	tracked := Max(spent[0] + spent[1] + spent[2], 1), shown := 0
	for pair in [[1, "Gather"], [2, "Convert"], [0, "Other"]] {
		kind := pair[1], name := pair[2]
		pct := (name = "Other") ? 100 - shown : Round(spent[kind] * 100 / tracked)
		shown += pct
		d["hour_" name "_F"] := Hms(spent[kind]), d["hour_" name "_P"] := pct "%"
	}

	; honey totals
	current := perMinute[minutes + 1], earned := current - perMinute[1]
	secs := Max(DateDiff(A_Now, StartTime, "Seconds"), 1), session := current - StartHoney
	average := session * 3600 / secs
	if Hourly.reports {
		d["hour_increase"] := (earned >= Hourly.lastEarned) ? "1" : "0"
		diff := Hourly.lastAverage ? (average - Hourly.lastAverage) * 100 / Abs(Hourly.lastAverage) : 0
		d["honey_change"] := "(" (diff >= 0 ? "+" Ceil(diff) : Floor(diff)) "%)"
	} else
		d["hour_increase"] := -1, d["honey_change"] := ""
	if !test
		Hourly.reports++, Hourly.lastEarned := earned, Hourly.lastAverage := average
	d["honey_earned_F"] := FormatHoney(earned), d["honey_average_F"] := FormatHoney(average)
	d["session_total_F"] := FormatHoney(session), d["current_honey_F"] := FormatHoney(current)
	d["session_time_F"] := Hms(secs)

	; buff rows: a cell per minute (0..1 of the buff's top value); the side number is the average while gathering
	rows := []
	white := WagDense(Buffs["whiteboost"]), red := WagDense(Buffs["redboost"]), blue := WagDense(Buffs["blueboost"])
	strongest := []
	Loop 601
		strongest.Push(Max(white[A_Index], red[A_Index], blue[A_Index]))
	rows.Push(Map("name", "Field boost", "icon", "boost", "color", 0xff5aa8f0, "cells", Cells(strongest, 10, minutes)
		, "parts", [["x" GatherAverage("whiteboost", upTo), 0xffe8eef8], ["x" GatherAverage("redboost", upTo), 0xfff07070], ["x" GatherAverage("blueboost", upTo), 0xff5aa8f0]]))
	for b in [["haste", "Haste", 0xffe8eef8], ["focus", "Focus", 0xff4ee06a], ["bombcombo", "Bomb combo", 0xffa9b4c8]
		, ["balloonaura", "Balloon aura", 0xff6a86f0], ["inspire", "Inspire", 0xfff4e04a], ["reindeerfetch", "Reindeer fetch", 0xffe05a5a]] {
		top := (b[1] = "inspire") ? Max(Ceil(Highest(Buffs["inspire"]) / 5) * 5, 5) : 10
		rows.Push(Map("name", b[2], "icon", b[1], "color", b[3], "cells", Cells(WagDense(Buffs[b[1]]), top, minutes), "avg", "x" GatherAverage(b[1], upTo)))
	}
	for b in [["honeymark", "Honey mark", 0xffffd119, 3], ["pollenmark", "Pollen mark", 0xffffe994, 3], ["festivemark", "Festive mark", 0xffe0604f, 1]
		, ["popstar", "Pop star", 0xff3aa8ff, 1], ["melody", "Melody", 0xfff0f0f0, 1], ["bear", "Bear morph", 0xffc8894f, 1]
		, ["babylove", "Baby love", 0xff8de4f3, 1], ["jbshare", "Jelly share", 0xfff9ccff, 1], ["guiding", "Guiding star", 0xffffef8e, 1]] {
		dense := WagDense(Buffs[b[1]]), on := 0, slots := Max(upTo // 6, 1)
		Loop slots
			on += (dense[A_Index] > 0)
		if (b[4] = 1)
			Loop 601
				dense[A_Index] := (dense[A_Index] > 0) ? 1 : 0
		rows.Push(Map("name", b[2], "icon", b[1], "color", b[3], "cells", Cells(dense, b[4], minutes), "avg", Round(on * 100 / slots) "%"))
	}
	d["buffs"] := rows

	active := []
	for b in [["clock", "Clock"], ["blessing", "blessing"], ["bloat", "Bloat"], ["tideblessing", "TideBlessing"], ["mondo", "mondo"]]
		v := Latest(Buffs[b[1]]), active.Push(Map("icon", b[2], "value", "x" v, "on", v > 0))
	d["active"] := active

	; planters and nectar
	mode := IniRead(CONFIG, "Planters", "PlanterMode", 0), nowUtc := UnixNow(), planters := []
	Loop 3 {
		p := Map(), n := A_Index
		p["name"] := IniRead(CONFIG, "Planters", "PlanterName" n, "None"), p["field"] := IniRead(CONFIG, "Planters", "PlanterField" n, "None")
		p["nectar"] := IniRead(CONFIG, "Planters", "PlanterNectar" n, "None")
		harvest := IniRead(CONFIG, "Planters", "PlanterHarvestTime" n, 0), est := IniRead(CONFIG, "Planters", "PlanterEstPercent" n, 0)
		if (p["name"] = "")
			p["name"] := "None"
		left := IsNumber(harvest) ? harvest - nowUtc : 0
		p["remain"] := left, p["est"] := IsNumber(est) ? est : 0
		p["growth"] := (left <= 0) ? 100 : (p["est"] > 0) ? Max(Min(Round((p["est"] - left / 864) / p["est"] * 100), 100), 0) : 0
		p["left"] := (left > 360000) ? "Time unknown" : (left > 0) ? Hms(left) " left"
			: (mode = 1 && IniRead(CONFIG, "Planters", "MPlanterSmoking" n, 0)) ? "Smoking"
			: (mode = 1 && IniRead(CONFIG, "Planters", "MPlanterHold" n, 0)) ? "Holding" : "Ready"
		planters.Push(p)
	}
	d["planters"] := planters
	nectars := []
	for nx in [["comforting", "Comforting", 0xff7eb8e0], ["motivating", "Motivating", 0xffb08ef0], ["satisfying", "Satisfying", 0xffe3a6c9]
		, ["refreshing", "Refreshing", 0xff7fd88a], ["invigorating", "Invigorating", 0xfff07a64]] {
		nowPct := Latest(Buffs[nx[1]]), coming := 0
		for p in planters
			if (p["nectar"] = nx[1])
				coming += p["est"] - Max(p["remain"], 0) / 864
		nectars.Push(Map("name", nx[2], "icon", nx[2], "color", nx[3], "now", nowPct, "proj", Max(Min(coming, 100 - nowPct), 0)))
	}
	d["nectar"] := nectars

	; counters, bot panel and the footer facts
	st := []
	for i, c in Counters
		st.Push([c[1], c[2], c[2] - CountersBefore[i]])
	d["stats"] := st
	d["bot"] := BotPanel()
	d["field"] := IniRead(CONFIG, "Gather", "FieldName1", "—"), d["hive"] := IniRead(CONFIG, "Settings", "HiveSlot", "—")
	d["ocr"] := TextReader ? "On" : "Off", d["os"] := WindowsName(), d["version"] := version
	return d
}

; each new hour starts with the last known values (with or without a report)
NewHour() {
	for i, c in Counters
		CountersBefore[i] := c[2]
	lastBag := 0, lastActivity := 0
	for s, v in Bag
		lastBag := v
	for s, v in Activity
		lastActivity := v
	Bag.Clear(), Bag[0] := lastBag
	Activity.Clear(), Activity[0] := lastActivity
	for name, series in Map("bag", Bag, "activity", Activity) {
		for s, v in Early[name]
			series[s] := v
		Early[name].Clear()
	}
	for name, series in Buffs
		series.Clear()
}

; honey at each minute 0..60 of the hour starting at startUnix (61 values)
HoneyByMinute(startUnix) {
	out := []
	Loop 61
		out.Push(HoneyAt(startUnix + (A_Index - 1) * 60))
	; minutes with no reading around them: use the nearest known value
	known := ""
	for v in out
		if (v != "") {
			known := v
			break
		}
	for i, v in out
		(v = "") ? (out[i] := (known = "" ? StartHoney : known)) : (known := v)
	return out
}

; honey at a moment: between two readings it is drawn straight; before the first or after the last there is none ("")
; (a reading far below the highest is a misread and is skipped)
HoneyAt(unix) {
	top := 0
	for r in Honey
		top := Max(top, r[2])
	prev := ""
	for r in Honey {
		if (r[2] < top / 8)
			continue
		if (r[1] >= unix) {
			if (prev = "")
				return (r[1] - unix <= 90) ? r[2] : ""
			span := r[1] - prev[1]
			return span ? prev[2] + (r[2] - prev[2]) * (unix - prev[1]) / span : r[2]
		}
		prev := r
	}
	return (prev != "" && unix - prev[1] <= 90) ? prev[2] : ""
}

Cells(dense, top, minutes) {
	c := []
	Loop 60 {
		if (A_Index > minutes || !top) {
			c.Push(0)
			continue
		}
		sum := 0, base := (A_Index - 1) * 10
		Loop 10
			sum += dense[base + A_Index]
		c.Push(sum / 10 / top)
	}
	return c
}

; a buff's average over the slots spent gathering this hour
GatherAverage(name, upTo) {
	keys := [], total := 0, n := 0
	for s in Activity
		keys.Push(s)
	for i, s in keys {
		if (Activity[s] != 1)
			continue
		e := (i < keys.Length) ? keys[i + 1] : upTo
		for slot, v in Buffs[name]
			if (slot >= s // 6 && slot <= e // 6 && IsNumber(v))
				total += v, n++
	}
	return n ? Round(total / n, 2) : 0
}

Highest(series) {
	top := 0
	for k, v in series
		if IsNumber(v)
			top := Max(top, v)
	return top
}

Latest(series) {
	Loop 601
		if (series.Has(601 - A_Index) && series[601 - A_Index] > 0)
			return series[601 - A_Index]
	return 0
}

BotPanel() {
	posts := IniRead(BOTFILE, "Bot", "Posts", 0), fails := IniRead(BOTFILE, "Bot", "Fails", 0)
	ok := IniRead(BOTFILE, "Bot", "LastOK", ""), bad := IniRead(BOTFILE, "Bot", "LastFail", ""), ms := IniRead(BOTFILE, "Bot", "LastMs", "")
	if (ok = "" && bad = "")
		state := "No posts yet", colour := 0xff8d9cba
	else if (bad != "" && (ok = "" || DateDiff(bad, ok, "Seconds") > 0))
		state := "Problem: " IniRead(BOTFILE, "Bot", "LastError", ""), colour := 0xfff07885
	else
		state := "Online", colour := 0xff5bd99a
	return Map("state", state, "color", colour, "posts", posts, "fails", fails, "last", (ok = "") ? "—" : FormatTime(ok, "HH:mm"), "ms", (ms = "") ? "—" : ms " ms")
}

; counts an upload in waggle_bot.ini (shared with Status.ahk, so it adds to the stored numbers)
WagBotCount(ok, problem, ms) {
	try {
		IniWrite IniRead(BOTFILE, "Bot", ok ? "Posts" : "Fails", 0) + 1, BOTFILE, "Bot", ok ? "Posts" : "Fails"
		IniWrite A_Now, BOTFILE, "Bot", ok ? "LastOK" : "LastFail"
		ok ? IniWrite(ms, BOTFILE, "Bot", "LastMs") : IniWrite(problem, BOTFILE, "Bot", "LastError")
	}
}
WagBot(key, value) {
	try IniWrite value, BOTFILE, "Bot", key
}

; ---------------------------------------------------------------------------
;  the "session started" message (posted by Status.ahk)
; ---------------------------------------------------------------------------
SessionMessage() {
	wait := 60 * (59 - A_Min) + (60 - A_Sec)
	text := "Hourly reports start in **" wait // 60 "m " Mod(wait, 60) "s**\n"
		. "Stat monitor: **v" version "**  \u00B7  Windows: **" WindowsName() "**\n"
		. (TextReader ? "Honey reading: **on**  \u00B7  honey now: **" (StartHoney ? FormatHoney(StartHoney) : "not read yet") "**"
			: "Honey reading: **off** (Windows has no text reader), so the honey graphs stay empty")
	if (A_Args.Length >= 1 && A_Args[1] != "") {
		fields := []
		Loop 3
			if ((f := IniRead(CONFIG, "Gather", "FieldName" A_Index, "None")) != "None" && f != "")
				fields.Push(f)
		items := ""
		Loop 6
			if (IniRead(CONFIG, "Boost", "HotkeyWhile" (A_Index + 1), "Never") != "Never")
				items .= (items = "" ? "" : ", ") "#" (A_Index + 1)
		mode := IniRead(CONFIG, "Planters", "PlanterMode", 0)
		text .= "\n\nFields: **" Join(fields, ", ") "**\nHotbar items: **" (items = "" ? "none" : items) "**\n"
			. "Planters: **" ((mode = 2) ? "on (" IniRead(CONFIG, "Planters", "MaxAllowedPlanters", 0) ")" : (mode = 1) ? "on (manual)" : "off") "**\n"
			. "Hive slot: **" IniRead(CONFIG, "Settings", "HiveSlot", "?") "**"
	}
	ToStatus('{"embeds": [{"title": "\u2B22  Session started", "description": "' text '", "color": "16103739", '
		. '"footer": {"text": "Waggle Hub \u00B7 Session"}, "timestamp": "' FormatTime(A_NowUTC, "yyyy-MM-ddTHH:mm:ssZ") '"}]}')
}

; a ready Discord message for Status.ahk to post (WM_COPYDATA)
ToStatus(json) {
	if (TESTURL != "")
		return FileAppend(json "`n", A_Temp "\waggle_status_test.txt", "UTF-8")
	DetectHiddenWindows True
	if !(hwnd := WinExist("Status.ahk ahk_class AutoHotkey"))
		return
	data := Buffer(3 * A_PtrSize, 0)
	NumPut("Ptr", (StrLen(json) + 1) * 2, "Ptr", StrPtr(json), data, A_PtrSize)
	try SendMessage 0x004A, 0, data, , "ahk_id " hwnd, , , , 10000
}

; ---------------------------------------------------------------------------
;  small helpers
; ---------------------------------------------------------------------------
TimeZoneSeconds() => DateDiff(A_Now, A_NowUTC, "Seconds")

; 4 significant figures with M / B / T / Qa / Qi, e.g. 79.62 B; below a million with thousands separators
FormatHoney(n) {
	static names := ["M", "B", "T", "Qa", "Qi"]
	n := Round(n)
	if (Abs(n) < 1000000)
		return RegExReplace(n, "\G\d+?(?=(\d{3})+(?:\D|$))", "$0,")
	step := Min((StrLen(Abs(n)) - 7) // 3 + 1, names.Length)
	v := n / 10 ** (3 * step + 3)
	digits := (Abs(v) >= 100) ? 1 : (Abs(v) >= 10) ? 2 : 3
	return RTrim(RTrim(Format("{:." digits "f}", v), "0"), ".") " " names[step]
}

FormatNumber(n) => FormatHoney(n)                 ; the name WaggleReport.ahk uses

Hms(secs) {
	secs := Round(secs), h := secs // 3600, m := Mod(secs, 3600) // 60, s := Mod(secs, 60)
	return (h ? h "h " : "") ((h || m) ? m "m " : "") s "s"
}

WindowsName() {
	static name := ""
	if (name = "")
		try for os in ComObjGet("winmgmts:").ExecQuery("SELECT Caption FROM Win32_OperatingSystem")
			name := Trim(RegExReplace(os.Caption, "i)^\S*Microsoft\S*\s*|^Windows\s*"))
	return (name = "") ? "unknown" : name
}

Join(list, sep) {
	out := ""
	for v in list
		out .= (A_Index > 1 ? sep : "") v
	return (out = "") ? "none" : out
}

; ---------------------------------------------------------------------------
;  preview: a report from sample data, saved as a picture (for developers)
; ---------------------------------------------------------------------------
Preview(file) {
	global StartHoney, StartTime
	hourStart := DateAdd(FormatTime(A_Now, "yyyyMMddHH") "0000", -1, "Hours")
	startUnix := DateDiff(hourStart, "19700101000000", "Seconds") - TimeZoneSeconds()
	Honey.Length := 0, value := 170e12
	Loop 181 {                                            ; 12 hours, a reading every 4 minutes
		at := startUnix + 3600 - (181 - A_Index) * 240
		value += (Mod(A_Index, 15) < 4) ? 4e11 : 4e10
		Honey.Push([at, value])
	}
	StartHoney := Honey[1][2], StartTime := DateAdd(A_Now, -12, "Hours")
	Activity.Clear()
	for s, kind in Map(0, 2, 180, 1, 780, 2, 1080, 1, 1680, 2, 1832, 1, 2580, 2, 2880, 1, 3480, 2)
		ActivityMsg(kind, s)
	Loop 600 {
		BagMsg((Mod(A_Index, 150) < 40) ? 100 : Min(100, Mod(A_Index, 150) * 0.9), A_Index * 6)
		slot := A_Index
		for name in ["haste", "focus", "bombcombo", "balloonaura", "whiteboost", "redboost"]
			Buffs[name][slot] := Mod(slot // 20 + StrLen(name), 11)
		Buffs["inspire"][slot] := 25, Buffs["honeymark"][slot] := Mod(slot, 4), Buffs["melody"][slot] := (Mod(slot, 50) < 10)
		Buffs["bear"][slot] := 1, Buffs["blessing"][slot] := 42, Buffs["bloat"][slot] := 4.5, Buffs["comforting"][slot] := 60
	}
	CounterMsg(3, 12), CounterMsg(4, 2), CounterMsg(5, 1)
	pReport := WaggleRenderReport(ReportData(False, hourStart))
	Gdip_SaveBitmapToFile(pReport, file)
	Gdip_DisposeImage(pReport)
}
