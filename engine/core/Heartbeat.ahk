; ============================================================================
;  Waggle Engine watchdog (Heartbeat.ahk)
;  Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
;
;  Written for Waggle Hub. It keeps the engine alive during a long run:
;   - every few seconds it asks the engine, background.ahk and Status.ahk
;     to answer (message 0x5556); each answers with its number 1, 2 or 3;
;   - the engine tells it the macro state (message 0x5552, item 23):
;     0 stopped, 1 paused, 2 running;
;   - if a part stops answering, or Roblox has been gone too long, it
;     restarts the engine, at most 3 tries per problem and 5 restarts an hour.
;
;  Compared with the watchdog the engine started with:
;   - a sleeping or locked PC no longer looks like a frozen engine: after a
;     long gap between checks the clocks start again instead of restarting;
;   - Roblox is only closed when Roblox itself is the problem (missing,
;     hung) or the first restart did not help, so a restart keeps you in
;     your server and on your hive;
;   - a restart counts as done only when the new engine answers, not when
;     its window appears;
;   - every step is written to the debug log in plain words, and the log
;     says which part went quiet and whether it closed or froze.
;
;  Test mode: run a copy with an ini file as the first argument. The ini can
;  change the script names, the engine to start, the limits and the log,
;  and in test mode Roblox is never touched.
; ============================================================================

#Requires AutoHotkey v2.0
#NoTrayIcon
#SingleInstance Force
Persistent
SetWorkingDir A_ScriptDir
DetectHiddenWindows True

global W := WatchSettings()
global Parts := [                                       ; answer number = position
	{ name: "Engine",     title: W.EngineTitle },
	{ name: "Background", title: W.BackgroundTitle },
	{ name: "Status",     title: W.StatusTitle } ]
global Heard := Map()                                   ; part name -> tick of its last answer
global RobloxSeen := 0
global MacroState := 0
global LastCheck := 0
global Restarts := []                                   ; ticks of restarts in the last hour
global Busy := False
global GaveUp := False                                 ; True after giving up, until the engine is started again
global EngineAnswered := 0                              ; tick of the engine's last own answer

ResetClocks()
OnMessage(0x5556, PartAnswered)
OnMessage(0x5552, ValueChanged)
SetTimer CheckOnce, W.EveryMs
return

; ---------------------------------------------------------------------------
;  settings (the ini is only read in test mode)
; ---------------------------------------------------------------------------
WatchSettings() {
	s := {
		Test: False,
		EngineScript: A_ScriptDir "\waggle_engine.ahk",
		EngineTitle: "waggle_engine ahk_class AutoHotkey",
		BackgroundTitle: "background.ahk ahk_class AutoHotkey",
		StatusTitle: "Status.ahk ahk_class AutoHotkey",
		ReadyTitle: "Waggle Hub engine ahk_class AutoHotkeyGUI",
		EveryMs: 5000,          ; time between checks
		QuietLimit: 120,        ; seconds without an answer before a restart
		RobloxLimit: 600,       ; seconds without a Roblox window (while running)
		SleepGap: 30,           ; a check this late means the PC slept
		Tries: 3,               ; restart tries per problem
		PerHour: 5,             ; restarts allowed in any hour
		BootWait: 300,          ; seconds for a new engine to answer
		Log: A_ScriptDir "\..\settings\debug_log.txt" }
	if (A_Args.Length && FileExist(A_Args[1])) {
		ini := A_Args[1], s.Test := True, s.Log := ini ".log"
		for key in ["EngineScript", "EngineTitle", "BackgroundTitle", "StatusTitle", "ReadyTitle", "Log"]
			s.%key% := IniRead(ini, "Watch", key, s.%key%)
		for key in ["EveryMs", "QuietLimit", "RobloxLimit", "SleepGap", "Tries", "PerHour", "BootWait"]
			s.%key% := Integer(IniRead(ini, "Watch", key, s.%key%))
	}
	return s
}

; ---------------------------------------------------------------------------
;  messages from the engine scripts
; ---------------------------------------------------------------------------
PartAnswered(wParam, *) {
	global EngineAnswered
	if (wParam >= 1 && wParam <= Parts.Length)
		Heard[Parts[wParam].name] := A_TickCount
	if (wParam = 1)
		EngineAnswered := A_TickCount
	return 0
}

ValueChanged(wParam, lParam, *) {
	global MacroState, GaveUp
	if (wParam = 23 && lParam != MacroState) {
		MacroState := lParam
		if Busy                 ; a restarted engine saying it runs is not an answer
			return 0
		GaveUp := False         ; started again from the hub: watch again
		ResetClocks()           ; time spent stopped or paused never counts against a part
	}
	return 0
}

ResetClocks() {
	global RobloxSeen
	for part in Parts
		Heard[part.name] := A_TickCount
	RobloxSeen := A_TickCount
}

; ---------------------------------------------------------------------------
;  the check, every few seconds
; ---------------------------------------------------------------------------
CheckOnce() {
	global LastCheck, RobloxSeen
	if Busy
		return
	now := A_TickCount
	if (LastCheck && now - LastCheck > W.SleepGap * 1000) {
		Note("Watchdog: the PC was asleep or busy for " Round((now - LastCheck) / 1000) " s, so the clocks start again.")
		ResetClocks()
	}
	LastCheck := now

	if (!W.Test && RobloxWindow())
		RobloxSeen := now
	for part in Parts
		if WinExist(part.title)
			try PostMessage 0x5556, 0, 0
	if (MacroState = 0 || GaveUp)
		return
	if (problem := FindProblem(now))
		Recover(problem)
}

FindProblem(now) {
	watched := (MacroState = 2) ? ["Engine", "Background", "Status"] : ["Engine", "Status"]
	for part in Parts {
		if !HasValue(watched, part.name)
			continue
		quiet := (now - Heard[part.name]) // 1000
		if (quiet > W.QuietLimit)
			return { part: part.name, roblox: False
				, text: PartLabel(part.name) (WinExist(part.title) ? " stopped answering for " quiet " s." : " has closed.") }
	}
	if (MacroState = 2 && !W.Test && (now - RobloxSeen) // 1000 > W.RobloxLimit)
		return { part: "Roblox", roblox: True, text: "Roblox has been gone for " W.RobloxLimit // 60 " minutes." }
	return ""
}

; ---------------------------------------------------------------------------
;  restarting the engine
; ---------------------------------------------------------------------------
Recover(problem) {
	global Busy, MacroState, Restarts, GaveUp
	Busy := True
	wasRunning := (MacroState = 2), MacroState := 0
	Restarts := InLastHour(Restarts)
	Loop W.Tries {
		if (Restarts.Length >= W.PerHour) {
			Note("Error: " problem.text " The engine was restarted " W.PerHour " times in the last hour, so it is left stopped. Start it again from Waggle Hub.")
			break
		}
		StopEngine()
		closeRoblox := problem.roblox || A_Index > 1 || RobloxHung()
		if (closeRoblox && !W.Test)
			CloseRoblox()
		Restarts.Push(A_TickCount)
		Note("Recovering: " problem.text " Restarting the engine (try " A_Index " of " W.Tries
			(W.Test ? "" : closeRoblox ? ", Roblox closed" : ", Roblox left open") ").")
		if StartEngine(wasRunning) {
			Tell("Error: " problem.text "`nThe watchdog restarted the engine.")
			Note("Recovered: the engine answers again.")
			Finished()
			return
		}
	}
	if (Restarts.Length < W.PerHour)
		Note("Error: " problem.text " The engine did not come back after " W.Tries " tries, so it is left stopped. Start it again from Waggle Hub.")
	GaveUp := True
	Finished()
}

; after a recovery: the time it took is neither a quiet part nor a PC sleep
Finished() {
	global Busy, LastCheck
	ResetClocks()
	LastCheck := A_TickCount
	Busy := False
}

StopEngine() {
	Loop 20 {
		if !(hwnd := WinExist(W.EngineTitle))
			return
		try ProcessClose WinGetPID(hwnd)
		Sleep 250
	}
}

; starts the engine (Start pressed again if it was running) and waits until it answers
StartEngine(pressStart) {
	started := A_TickCount
	try Run '"' A_AhkPath '" "' W.EngineScript '" "' (pressStart ? 1 : 0) '" "' A_ScriptHwnd '"'
	catch as e {
		Note("Watchdog: could not start the engine: " e.Message)
		return False
	}
	deadline := A_TickCount + W.BootWait * 1000
	while (A_TickCount < deadline) {
		if (WinExist(W.ReadyTitle) && WinExist(W.EngineTitle))
			try PostMessage 0x5556, 0, 0
		if (EngineAnswered > started)
			return True
		Sleep 1000
	}
	return False
}

; ---------------------------------------------------------------------------
;  Roblox
; ---------------------------------------------------------------------------
RobloxWindow() {
	DetectHiddenWindows False
	hwnd := WinExist("Roblox ahk_exe RobloxPlayerBeta.exe") || WinExist("Roblox ahk_exe ApplicationFrameHost.exe")
	DetectHiddenWindows True
	return hwnd
}

RobloxHung() {
	return (hwnd := RobloxWindow()) && DllCall("IsHungAppWindow", "Ptr", hwnd)
}

CloseRoblox() {
	for proc in ComObjGet("winmgmts:").ExecQuery("SELECT ProcessId FROM Win32_Process WHERE Name LIKE '%Roblox%' OR CommandLine LIKE '%ROBLOXCORPORATION%'")
		try ProcessClose proc.ProcessId
}

; ---------------------------------------------------------------------------
;  small helpers
; ---------------------------------------------------------------------------
PartLabel(name) => (name = "Engine") ? "The engine" : (name = "Background") ? "The background reader" : "The status reporter"

HasValue(list, value) {
	for item in list
		if (item = value)
			return True
	return False
}

InLastHour(ticks) {
	kept := []
	for t in ticks
		if (A_TickCount - t < 3600000)
			kept.Push(t)
	return kept
}

; a line in the debug log the hub shows: "[mm/dd][HH:mm:ss] text"
; (tried again for a moment if the hub happens to be reading the file)
Note(text) {
	line := "[" FormatTime(, "MM/dd][HH:mm:ss") "] " text "`n"
	Loop 20 {
		try {
			FileAppend line, W.Log, "UTF-8-RAW"
			return
		}
		Sleep 50
	}
}

; a status line for the engine (and its Discord messages), sent as WM_COPYDATA
Tell(text) {
	data := Buffer(3 * A_PtrSize, 0)
	NumPut("Ptr", (StrLen(text) + 1) * 2, "Ptr", StrPtr(text), data, A_PtrSize)
	try SendMessage 0x004A, 0, data, , W.EngineTitle
}
