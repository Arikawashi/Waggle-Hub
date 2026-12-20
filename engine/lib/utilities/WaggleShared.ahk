; ============================================================================
;  Waggle Hub shared helpers (WaggleShared.ahk)
;  Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
;
;  Small helpers the engine's helper scripts (background.ahk, Status.ahk,
;  StatMonitor.ahk) all need, kept in one place so they cannot drift apart.
;  Each script is a separate process, so each #Includes this file.
; ============================================================================

; seconds since 1970-01-01 (UTC), the time stamps the engine and the hub use
UnixNow() => DateDiff(A_NowUTC, "19700101000000", "Seconds")

; the engine's setting names by number, as sent in messages 0x5552 (numbers) and 0x5553 (text):
; lib\data\enum\EnumInt.ahk and EnumStr.ahk each build an array "arr" in the order the engine numbers them
IntNames() {
	#Include "%A_ScriptDir%\..\lib\data\enum\EnumInt.ahk"
	return arr
}
StrNames() {
	#Include "%A_ScriptDir%\..\lib\data\enum\EnumStr.ahk"
	return arr
}
