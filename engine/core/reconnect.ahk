; ============================================================================
;  Waggle Engine: reconnect. Closing Roblox, the disconnect check and rejoining (private, fallback and public servers), and claiming a hive.
;  Moved out of core\waggle_engine.ahk unchanged on 2026-12-19 (function definitions only; they use the same
;  global variables as before). Included at the end of waggle_engine.ahk.
;  GPL-3.0: this code started in an earlier GPL-3.0 macro; its copyright and credits are in THIRD_PARTY_NOTICES.md.
; ============================================================================

CloseRoblox()
{
	; if roblox exists, activate it and send Esc+L+Enter
	if (hwnd := GetRobloxHWND())
	{
		GetRobloxClientPos(hwnd)
		if (windowHeight >= 500) ; requirement for L to activate "Leave"
		{
			ActivateRoblox()
			PrevKeyDelay := A_KeyDelay
			SetKeyDelay 250+KeyDelay
			send "{" SC_Esc "}{" SC_L "}{" SC_Enter "}"
			SetKeyDelay PrevKeyDelay
		}
		try WinClose "Roblox"
		Sleep 500
		try WinClose "Roblox"
		Sleep 4500 ;Delay to prevent Roblox Error Code 264
	}
	; kill any remnant processes
	for p in ComObjGet("winmgmts:").ExecQuery("SELECT * FROM Win32_Process WHERE Name LIKE '%Roblox%' OR CommandLine LIKE '%ROBLOXCORPORATION%'")
		ProcessClose p.ProcessID
}

DisconnectCheck(testCheck := 0)
{
	global LastClock, LastGingerbread, HiveSlot, PrivServer, TotalDisconnects, SessionDisconnects, ReconnectMethod, PublicFallback, resetTime, state, objective
		, PlanterName1, PlanterName2, PlanterName3, PlanterHarvestTime1, PlanterHarvestTime2, PlanterHarvestTime3
		, MacroState, ReconnectDelay
		, FallbackServer1, FallbackServer2, FallbackServer3, beesmasActive
	static ServerLabels := Map(0,"Public Server", 1,"Private Server", 2,"Fallback Server 1", 3,"Fallback Server 2", 4,"Fallback Server 3")

	; return if not disconnected or crashed
	ActivateRoblox()
	GetRobloxClientPos()
	if ((windowWidth > 0) && !WinExist("Roblox Crash")) {
		pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2 "|" windowY+windowHeight//2 "|200|80")
		if (Gdip_ImageSearch(pBMScreen, bitmaps["disconnected"], , , , , , 2) != 1) {
			Gdip_DisposeImage(pBMScreen)
			return 0
		}
		Gdip_DisposeImage(pBMScreen)
	}

	; end any residual movement and set reconnect start time
	Click "Up"
	nm_endWalk()
	ReconnectStart := nowUnix()
	nm_updateAction("Reconnect")

	; wait for any requested delay time (e.g. from remote control or daily reconnect)
	if (ReconnectDelay) {
		nm_setStatus("Waiting", ReconnectDelay " seconds before Reconnect")
		Sleep 1000*ReconnectDelay
		ReconnectDelay := 0
	}
	else if (MacroState = 2) {
		TotalDisconnects:=TotalDisconnects+1
		SessionDisconnects:=SessionDisconnects+1
		PostSubmacroMessage("StatMonitor", 0x5555, 6, 1)
		IniWrite TotalDisconnects, "settings\wh_config.ini", "Status", "TotalDisconnects"
		IniWrite SessionDisconnects, "settings\wh_config.ini", "Status", "SessionDisconnects"
		; [Waggle] readable log: what was happening when the game disconnected
		wagWas := StrReplace(StrReplace(state ": " objective, "`r"), "`n", " - ")
		; (no word "Disconnected" here: Status.ahk pings on it, and the line below already pings once)
		nm_setStatus("Reason", "Lost the game " (WinExist("Roblox Crash") ? "(Roblox crashed)" : (windowWidth > 0) ? "(the game showed its connection-lost box)" : "(the Roblox window closed)") " while " wagWas)
		nm_setStatus("Disconnected", "Reconnecting")
	}

	; obtain link codes from Private Server and Fallback Server links
	PossibleServers := Map()
	for index,server in ["PrivServer", "FallbackServer1", "FallbackServer2", "FallbackServer3"] {
		if (%server% && (StrLen(%server%) > 0)) {
			(PossibleServers[index] := Map()).CaseSense := 0, PossibleServers[index]["link"] := %server% ;httplink used for browser reconnect
			if RegexMatch(%server%, "i)(?<=privateServerLinkCode=)(.{32})", &linkCode)
				PossibleServers[index]["code"] := linkCode[0], PossibleServers[index]["type"] := "LinkCode"
			else if RegexMatch(%server%, "i)(?<=share\?code=)(.{32})(?=&type=Server)", &ShareCode)
				PossibleServers[index]["code"] :=  ShareCode[0], PossibleServers[index]["type"] := "ShareCode"
			else
				nm_setStatus("Error", ServerLabels[index] " Invalid")
		}
	}
	; public server
	PossibleServers[0] := Map("type", "None", "code", "")

	; main reconnect loop
	usingBrowser := false
	Loop {
		;Decide Server
		server := ((A_Index <= 20) && PossibleServers.Has(n := (A_Index-1)//5 + 1)) ? n : ((PublicFallback = 0) && (n := ObjMinIndex(PossibleServers))) ? n : 0
		;tooltip(reconnect_debug := "server: " server "(" ServerLabels[server] " : " PossibleServers[server]["type"] "): [" A_Index "]`n" PossibleServers[server]["code"])
		;Wait For Success
		i := A_Index, success := 0
		Loop 5 {
			;Close browser tabs if browser was used
			if usingBrowser
				CloseBrowserTabs()
			usingBrowser := false
			;START
			switch (ReconnectMethod = "Browser") ? 0 : Mod(i, 5) {
				case 1,2:
				;Close Roblox
				CloseRoblox()
				;Run Server Deeplink
				nm_setStatus("Attempting", ServerLabels[server])
				RunDeeplink(PossibleServers[server]["type"], PossibleServers[server]["code"])

				case 3,4:
				;Run Server Deeplink (without closing)
				nm_setStatus("Attempting", ServerLabels[server])
				RunDeeplink(PossibleServers[server]["type"], PossibleServers[server]["code"])

				default:
				if server {
					;Close Roblox
					CloseRoblox()
					;Run Server Link (legacy method w/ browser)
					nm_setStatus("Attempting", ServerLabels[server] " (Browser)")
					RunBrowser(PossibleServers[server]["link"])
					usingBrowser := true
				} else {
					;Close Roblox
					(i = 1) && CloseRoblox()
					;Run Server Link (spam deeplink method)
					RunDeeplink()
				}
			}
			;STAGE 1 - wait for Roblox window
			Loop 240 {
				if GetRobloxHWND() {
					ActivateRoblox()
					nm_setStatus("Detected", "Roblox Open")
					break
				}
				if (A_Index = 240) {
					nm_setStatus("Error", "No Roblox Found`nRetry: " i)
					break 2
				}
				Sleep 1000 ; timeout 4 mins, wait for any Roblox update to finish
			}
			;STAGE 2 - wait for loading screen (or loaded game)
			Loop 180 {
				ActivateRoblox()
				if !GetRobloxClientPos() {
					nm_setStatus("Warning", "Disconnected during Reconnect")
					continue 2
				}
				pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+30 "|" windowWidth "|" windowHeight-30)
				if (Gdip_ImageSearch(pBMScreen, bitmaps["loading"], , , , , 150, 4) = 1) {
					Gdip_DisposeImage(pBMScreen)
					nm_setStatus("Detected", "Game Open")
					break
				}
				if (Gdip_ImageSearch(pBMScreen, bitmaps["science"], , , , , 150, 2) = 1) {
					Gdip_DisposeImage(pBMScreen)
					nm_setStatus("Detected", "Game Loaded")
					success := 1
					break 2
				}
				if (Gdip_ImageSearch(pBMScreen, bitmaps["disconnected"], , , , , , 2) = 1) {
					Gdip_DisposeImage(pBMScreen)
					nm_setStatus("Warning", "Disconnected during Reconnect")
					continue 2
				}
				Gdip_DisposeImage(pBMScreen)
				if (A_Index = 180) {
					nm_setStatus("Error", "No BSS Found`nRetry: " i)
					break 2
				}
				Sleep 1000 ; timeout 3 mins, slow loading
			}
			;STAGE 3 - wait for loaded game
			Loop 180 {
				ActivateRoblox()
				if !GetRobloxClientPos() {
					nm_setStatus("Warning", "Disconnected during Reconnect")
					continue 2
				}
				pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+30 "|" windowWidth "|" windowHeight-30)
				if ((Gdip_ImageSearch(pBMScreen, bitmaps["loading"], , , , , 150, 4) = 0) || (Gdip_ImageSearch(pBMScreen, bitmaps["science"], , , , , 150, 2) = 1)) {
					Gdip_DisposeImage(pBMScreen)
					nm_setStatus("Detected", "Game Loaded")
					success := 1
					break 2
				}
				if (Gdip_ImageSearch(pBMScreen, bitmaps["disconnected"], , , , , , 2) = 1) {
					Gdip_DisposeImage(pBMScreen)
					nm_setStatus("Warning", "Disconnected during Reconnect")
					continue 2
				}
				Gdip_DisposeImage(pBMScreen)
				if (A_Index = 180) {
					nm_setStatus("Error", "BSS Load Timeout`nRetry: " i)
					break 2
				}
				Sleep 1000 ; timeout 3 mins, slow loading
			}
		}

		;Successful Reconnect
		if (success = 1)
		{
			if usingBrowser
				CloseBrowserTabs(), Sleep(1000) ;addition sleep, prevent not tabbing back to roblox
			ActivateRoblox()
			GetRobloxClientPos()
			MouseMove windowX + windowWidth//2, windowY + windowHeight//2
			duration := DurationFromSeconds(ReconnectDuration := (nowUnix() - ReconnectStart), "mm:ss")
			nm_setStatus("Completed", "Reconnect`nTime: " duration " - Attempts: " i)
			; [Waggle] say which kind of server it joined, and warn when a private server was set but a public one was joined
			nm_setStatus("Reason", "Rejoined a " ServerLabels[server] ((server = 0 && PossibleServers.Count > 1) ? " - your private/fallback servers did not work, so it joined a public server (turn off 'Fallback to Public Server' to keep trying private)" : ""))
			Sleep 500

			LastClock:=nowUnix()
			IniWrite LastClock, "settings\wh_config.ini", "Collect", "LastClock"
			if (beesmasActive)
			{
				LastGingerbread += ReconnectDuration ? ReconnectDuration : 300
				IniWrite LastGingerbread, "settings\wh_config.ini", "Collect", "LastGingerbread"
			}
			Loop 3 {
				PlanterHarvestTime%A_Index% += PlanterName%A_Index% ? (ReconnectDuration ? ReconnectDuration : 300) : 0
				IniWrite PlanterHarvestTime%A_Index%, "settings\wh_config.ini", "Planters", "PlanterHarvestTime" A_Index
			}

			if (server > 1) ; swap PrivServer and FallbackServer - original PrivServer probably has an issue
			{
				n := server - 1
				temp := PrivServer, PrivServer := FallbackServer%n%, FallbackServer%n% := temp
				MainGui["PrivServer"].Value := PrivServer
				MainGui["FallbackServer" n].Value := FallbackServer%n%
				IniWrite PrivServer, "settings\wh_config.ini", "Settings", "PrivServer"
				IniWrite FallbackServer%n%, "settings\wh_config.ini", "Settings", "FallbackServer" n
				PostSubmacroMessage("Status", 0x5553, 10, 6)
			}
			PostSubmacroMessage("Status", 0x5552, 221, (server = 0))

			if (testCheck || (nm_claimHiveSlot() = 1))
				return 1
		}

		RunDeeplink(type:="", code:=""){
			switch type {
				case "LinkCode":
					try Run '"roblox://placeID=1537690962&linkcode=' code '"'
				case "ShareCode":
					try Run '"roblox://navigation/share_links?code=' code '&type=Server"'
				default:
					try Run '"roblox://placeID=1537690962"'
			}
		}

		RunBrowser(url){
			static cmd := Buffer(512), init := (DllCall("shlwapi\AssocQueryString", "Int",0, "Int",1, "Str","http", "Str","open", "Ptr",cmd.Ptr, "IntP",512),
			DllCall("Shell32\SHEvaluateSystemCommandTemplate", "Ptr",cmd.Ptr, "PtrP",&pEXE:=0,"Ptr",0,"PtrP",&pPARAMS:=0))
			, exe := (pEXE > 0) ? StrGet(pEXE) : ""
			, params := (pPARAMS > 0) ? StrGet(pPARAMS) : ""

			;seems like ShellRun is less consistent
			if ((StrLen(exe) > 0) && (StrLen(params) > 0)) {
				ShellRun(exe, StrReplace(params, "%1", url))
				;tooltip(reconnect_debug . "`nShellRun")
			}
			else {
				Run('"' url '"')
				;tooltip(reconnect_debug . "`nRun")
			}
		}

		CloseBrowserTabs(){
			for hwnd in WinGetList(,, "Program Manager")
			{
				p := WinGetProcessName("ahk_id " hwnd)
				if (InStr(p, "Roblox") || InStr(p, "AutoHotkey"))
					continue ; skip roblox and AHK windows
				title := WinGetTitle("ahk_id " hwnd)
				if (title = "")
					continue ; skip empty title windows
				s := WinGetStyle("ahk_id " hwnd)
				if ((s & 0x8000000) || !(s & 0x10000000))
					continue ; skip NoActivate and invisible windows
				s := WinGetExStyle("ahk_id " hwnd)
				if ((s & 0x80) || (s & 0x40000) || (s & 0x8))
					continue ; skip ToolWindow and AlwaysOnTop windows
				try
				{
					WinActivate "ahk_id " hwnd
					Sleep 500
					Send "^{w}"
				}
				break
			}
		}
	}
}

;Note might have to use for deeplinking if we have roblox admin issues
ShellRun(prms*)
{
	shellWindows := ComObject("Shell.Application").Windows
	desktop := shellWindows.FindWindowSW(0, 0, 8, 0, 1) ; SWC_DESKTOP, SWFO_NEEDDISPATCH

	; Retrieve top-level browser object.
	tlb := ComObjQuery(desktop,
		"{4C96BE40-915C-11CF-99D3-00AA004AE837}", ; SID_STopLevelBrowser
		"{000214E2-0000-0000-C000-000000000046}") ; IID_IShellBrowser

	; IShellBrowser.QueryActiveShellView -> IShellView
	ComCall(15, tlb, "ptr*", sv := ComValue(13, 0)) ; VT_UNKNOWN

	; Define IID_IDispatch.
	NumPut("int64", 0x20400, "int64", 0x46000000000000C0, IID_IDispatch := Buffer(16))

	; IShellView.GetItemObject -> IDispatch (object which implements IShellFolderViewDual)
	ComCall(15, sv, "uint", 0, "ptr", IID_IDispatch, "ptr*", sfvd := ComValue(9, 0)) ; VT_DISPATCH

	; Get Shell object.
	shell := sfvd.Application

	; IShellDispatch2.ShellExecute
	shell.ShellExecute(prms*)
}

nm_claimHiveSlot(){
	global KeyDelay, FwdKey, RightKey, LeftKey, BackKey, ZoomOut, HiveSlot, HiveConfirmed, SC_E, SC_Esc, SC_R, SC_Enter, bitmaps
	GetBitmap() {
		pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY "|400|125")
		loop 20 {
			for , bitmap in bitmaps["FriendJoin"] {
				if (Gdip_ImageSearch(pBMScreen, bitmap, , , , , , 6) = 1) {
					Gdip_DisposeImage(pBMScreen)
					MouseMove windowX+windowWidth//2-3, windowY+24
					Click
					MouseMove windowX+350, windowY+offsetY+100
					Sleep 500
					pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY "|400|125")
				}
			}
		}
		return pBMScreen
	}

	DetectHiveslots := 1
	Loop 5
	{
		ActivateRoblox()
		hwnd := GetRobloxHWND()
		offsetY := GetYOffset(hwnd)
		GetRobloxClientPos(hwnd)
		MouseMove windowX+350, windowY+offsetY+100

		;reset
		if (A_Index > 1)
		{
			resetTime:=nowUnix()
			PostSubmacroMessage("background", 0x5554, 1, resetTime)
			ActivateRoblox()
			PrevKeyDelay := A_KeyDelay
			SetKeyDelay 250+KeyDelay
			send "{" SC_Esc "}{" SC_R "}{" SC_Enter "}"
			SetKeyDelay PrevKeyDelay
			n := 0
			while ((n < 2) && (A_Index <= 80))
			{
				Sleep 100
				GetRobloxClientPos(hwnd)
				pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY "|" windowWidth "|50")
				n += (Gdip_ImageSearch(pBMScreen, bitmaps["emptyhealth"], , , , , , 10) = (n = 0))
				Gdip_DisposeImage(pBMScreen)
			}
			Sleep 1000
		}

		; detect unclaimed hive slots.
		if DetectHiveslots {
			; [Waggle] always try hive 1 first (nearest the red cannon), then the lowest free one, not the last hive used
			preferred := (ClaimMethod = "Detect") ? 0 : 1
			if ClaimMethod = "Detect" {
				slots := nm_detectHiveSlots()
				if (!preferred) { ; [Waggle] lowest free hive, 1 first
					for i, slot in slots {
						if (slot.Claimed = "Empty") {
							preferred := slot.HiveSlot
							break
						}
					}
				}
			}
			if (preferred) {
				movement := nm_spawnMoveTo(slotMove[preferred])
				nm_createWalk(movement)
				KeyWait "F14", "D T5 L"
				KeyWait "F14", "T20 L"
				nm_endWalk()
				sleep 500
				; [Waggle] from hive 1, step along the row one hive at a time and claim the first free one on the spot
				; (no reset and no full scan of the row; Detect mode checks only the hive it picked)
				wagSlot := preferred
				Loop ((ClaimMethod = "Detect") ? 1 : 7 - preferred) {
					if (A_Index > 1) {
						nm_createWalk(nm_Walk(9.2, LeftKey))
						KeyWait "F14", "D T5 L"
						KeyWait "F14", "T20 L"
						nm_endWalk()
						sleep 500
						wagSlot := preferred + A_Index - 1
					}
					pBMScreen := GetBitmap()
					if (Gdip_ImageSearch(pBMScreen, bitmaps["claimhive"], , , , , , 2, , 6) = 1)
						break
					Gdip_DisposeImage(pBMScreen), pBMScreen := 0
				}
				if pBMScreen {
					Gdip_DisposeImage(pBMScreen)
					Send "{" SC_E " down}"
					sleep 100
					Send "{" SC_E " up}"
					HiveConfirmed := 1
					HiveSlot := wagSlot
					MainGui["HiveSlot"].Text := HiveSlot
					IniWrite HiveSlot, "settings\wh_config.ini", "Settings", "HiveSlot"
					nm_setStatus("Claimed", "Hive Slot " HiveSlot)
					MouseMove windowX+350, windowY+offsetY+100
					return 1
				}
			}
			DetectHiveslots := 0
			continue
		}

		; old system
		
		;go to slot 1
		Sleep 500
		GetRobloxClientPos(hwnd)
		MouseMove windowX+350, windowY+offsetY+100
		send "{" ZoomOut " 8}"

		movement :=
		(
		'Send "{' RightKey ' down}"
		Walk(4)
		Send "{' FwdKey ' down}"
		Walk(20)
		Send "{' RightKey ' up}{' FwdKey ' up}"'
		)
		nm_createWalk(movement)
		KeyWait "F14", "D T5 L"
		KeyWait "F14", "T20 L"
		nm_endWalk()

		;check slots 1 to old HiveSlot
		; [Waggle] check all six from hive 1 and take the lowest free one
		HiveSlot := 6
		slots := Map()
		movement := nm_Walk(9.2, LeftKey)
		Loop HiveSlot
		{
			if (A_Index > 1)
			{
				nm_createWalk(movement)
				KeyWait "F14", "D T5 L"
				KeyWait "F14", "T20 L"
				nm_endWalk()
			}

			Sleep 500
			pBMScreen := GetBitmap()
			if (Gdip_ImageSearch(pBMScreen, bitmaps["claimhive"], , , , , , 2, , 6) = 1) {
				slots[A_Index] := 1, HiveSlot := A_Index ; [Waggle] first free hive: stop here and claim it
				Gdip_DisposeImage(pBMScreen)
				break
			}
			Gdip_DisposeImage(pBMScreen)
		}

		if (slots.Has(HiveSlot) && (ObjMinIndex(slots) = HiveSlot)) ; [Waggle] standing at the lowest free hive
			break
		else
		{
			if ((slot := ObjMinIndex(slots)) > 0)
			{
				movement := nm_Walk((HiveSlot - slot) * 9.2, RightKey)
				nm_createWalk(movement)
				KeyWait "F14", "D T5 L"
				KeyWait "F14", "T20 L"
				nm_endWalk()

				Sleep 500
				pBMScreen := GetBitmap()
				if (Gdip_ImageSearch(pBMScreen, bitmaps["claimhive"], , , , , , 2, , 6) = 1) {
					Gdip_DisposeImage(pBMScreen)
					HiveSlot := slot
					break
				}
				Gdip_DisposeImage(pBMScreen)
			}
			else {
				Loop (6 - HiveSlot)
				{
					nm_createWalk(movement)
					KeyWait "F14", "D T5 L"
					KeyWait "F14", "T20 L"
					nm_endWalk()

					Sleep 500
					pBMScreen := GetBitmap()
					if (Gdip_ImageSearch(pBMScreen, bitmaps["claimhive"], , , , , , 2, , 6) = 1) {
						Gdip_DisposeImage(pBMScreen)
						HiveSlot += A_Index
						break 2
					}
					Gdip_DisposeImage(pBMScreen)
				}
			}
		}

		nm_setStatus("Failed", "Claim Hive Slot" ((A_Index > 1) ? (" (Attempt " A_Index ")") : ""))
		if (A_Index = 5)
			return 0
	}

	SendInput "{" SC_E " down}"
	Sleep 100
	SendInput "{" SC_E " up}"
	HiveConfirmed := 1
	;update hive slot
	MainGui["HiveSlot"].Text := HiveSlot
	IniWrite HiveSlot, "settings\wh_config.ini", "Settings", "HiveSlot"
	nm_setStatus("Claimed", "Hive Slot " HiveSlot)
	MouseMove windowX+350, windowY+offsetY+100

	return 1
}

nm_ForceReconnect(wParam, *){
	Critical
	global ReconnectDelay := wParam
	nm_endWalk()
	CloseRoblox()
	return 0
}
