; ============================================================================
;  Waggle Engine: night and the Vicious Bee. Night detection, the night Memory Match, and finding and fighting the Vicious Bee (the hunt itself is switched off).
;  Moved out of core\waggle_engine.ahk unchanged on 2026-12-19 (function definitions only; they use the same
;  global variables as before). Included at the end of waggle_engine.ahk.
;  GPL-3.0: this code started in an earlier GPL-3.0 macro; its copyright and credits are in THIRD_PARTY_NOTICES.md.
; ============================================================================

nm_Night(){
	global CheckNight

	if CheckNight != 1
		return

	if !nm_confirmNight()
		return CheckNight := 0

	nm_NightMemoryMatch()
	nm_ViciousBee()
	CheckNight := 0
}

nm_confirmNight()
{
	isNight := 0
	nm_Reset(0, 0, 0)
	nm_setStatus("Confirming", "Night")
	ActivateRoblox()
	GetRobloxClientPos()

	Send "{" RotUp " 10}"

	loop 7
		Send("{" ZoomOut "}"), Sleep(25)

	pBMArea := Gdip_BitmapFromScreen(windowX+300 "|" windowY+windowHeight//2+50 "|" windowWidth-600 "|" windowHeight//2-50) ; searches bottom middle of the screen with offset

	for key, bitmap in bitmaps["confirm_night"] 
		if Gdip_ImageSearch(pBMArea, bitmap) = 1
			isNight := 1

	Gdip_DisposeImage(pBMArea)
	Send "{" RotDown " 4}"

	if isNight
		nm_SetStatus("Confirmed", "Night")
	else 
		nm_SetStatus("Aborting", "Not night")

	return isNight
}

nm_NightMemoryMatch(){
	; night (general) + no amulet + nightmm ready + night confirmed (last b/c reset)
	if (!nm_NightInterrupt() || nm_AmuletPrompt() || !(NightMemoryMatchCheck && (nowUnix()-LastNightMemoryMatch)>28800))
			return
	nm_MemoryMatch("Night")
}

nm_ViciousBee(){
	if nm_locateVB() = 0
		VBEnd({ result: VBResults.notfound, reason: "All fields checked" })
}

nm_locateVB(){ 
	global VBfieldStart, VBStart := nowUnix(), fieldsChecked := 0, attackingVB := 0
	; don't run if disabled or only daily bonus
	if (StingerCheck=0) || (StingerDailyBonusCheck=1 && (VBStart-VBLastKilled)<79200) {
		return -1 
	}

	static VBData := [
		{ field: "Pepper", enabled: StingerPepperCheck
		, bees: 35
		, reps: 1
		, lrdist: 20
		, fbdist: 7
		, initRight: 10
		, initFwd: 7 },

		{ field: "MountainTop", enabled: StingerMountainTopCheck
		, bees: 25
		, reps: 2
		, lrdist: 17
		, fbdist: 5.5
		, initRight: 8.5
		, initFwd: 10.5 },

		{ field: "Rose", enabled: StingerRoseCheck
		, bees: 15
		, reps: 2
		, lrdist: 13
		, fbdist: 6
		, initRight: 6.5
		, initFwd: 12 },

		{ field: "Cactus", enabled: StingerCactusCheck
		, bees: 15
		, reps: 1
		, lrdist: 26
		, fbdist: 5.5
		, initRight: 13
		, initFwd: 3.7 },

		{ field: "Spider", enabled: StingerSpiderCheck
		, bees: 5
		, reps: 2
		, lrdist: 21
		, fbdist: 5.7
		, initRight: 10.5
		, initFwd: 9.5 },

		{ field: "Clover", enabled: StingerCloverCheck
		, bees: 0
		, reps: 2
		, lrdist: 22
		, fbdist: 5.7
		, initRight: 11
		, initFwd: 10 }
	]

	for data in VBData { ; if no fields enabled, return
		if data.enabled
			break
		if A_Index = VBData.Length
			return -2
	}

	
	nm_setStatus("Starting", "Vicious Bee Cycle")
	nm_updateAction("Stingers")

	for data in VBData
	{
		if !data.enabled || data.bees >= HiveBees
			continue
		; This is built into the game
		if (nowUnix() - VBStart) > 300
			return VBEnd('Timeout - 5 minute limit')

		fieldsChecked++
		global VBfieldStart := nowUnix()
		
		fieldloop:
		while (A_Index < 4) || attackingVB ; keep going to field if attacking vb, max 3 loops otherwise
		{
			nm_Reset(0, 2000, 0)
			nm_setStatus("Traveling", "Vicious Bee (" data.field ")" ((A_Index > 1) ? " — Attempt " A_Index : ""))
			nm_gotoField(data.field)
			
			if attackingVB {
				switch (vic := nm_killVB(data.field)).result {
					case VBResults.success, VBResults.failed: ; death message or timeout
						return VBEnd(vic)
					case VBResults.retry: ; return to field
						continue fieldloop
				}
			}
			nm_setStatus("Searching", "Vicious Bee (" data.field ")")

			if !DisableToolUse
				Click "Down"

			patterns := [
				nm_Walk(data.initRight, RightKey) "`n" nm_Walk(data.initFwd, FwdKey),
				nm_Walk(data.lrdist, LeftKey) "`n" nm_Walk(data.fbdist, BackKey) "`n" nm_Walk(data.lrdist, RightKey) "`n" nm_Walk(data.fbdist, BackKey),
				nm_Walk(data.lrdist, LeftKey)
			]

			Loop 3 { ; 1 alignment, 2 search
				i := A_Index
				Loop (i = 2 ? data.reps : 1) { ; only repeat for search pattern
					switch (vic := SearchforVB(patterns[i], data.field)).result {
						case VBResults.success, VBResults.failed, VBResults.dead: ; end loop
							return VBEnd(vic)
						case VBResults.retry: ; return to field
							continue fieldloop
					}
				}
			}

			; nothing found, no issues
			Click "Up"
			break fieldloop
		}
	}
	; vb not found
	return 0
}

VBEnd(vic){
	global VBLastKilled
	Click "Up"

	nm_setStatus("Completed"
	, "Vicious Bee — " vic.result  " — " vic.reason
	. "`nTime: " DurationFromSeconds(nowUnix() - VBStart, "mm:ss") 
	. "`nFields Checked: " fieldsChecked)

	if vic.result = VBResults.success {
		nm_IncrementStat("ViciousKills")

		IniWrite((VBLastKilled:=nowUnix()), "settings\wh_config.ini", "Collect", "VBLastKilled")
		return 1
	}
}

WalkwithVBCheck(movement, search:=true){
    local inactiveHoney := 0
    nm_OpenChat() ; just to ensure that chat is open 😭
    start := nowUnix()
    nm_createWalk(movement)
    KeyWait "F14", "D T5 L"
    while (GetKeyState("F14") && nowUnix()-start <= 20) ;20sec timeout
    {
        vic := nm_VBCheck()
		switch {
			case vic.result:
				if (!search && vic.result = VBResults.found) ; we dont care if VB is detected during atk phase
					continue

				nm_endWalk()
				return vic
			case !nm_activeHoney():
				if (inactiveHoney++ >= 10) { ; just increase inactive honey counter, break on 10
					nm_endWalk()
					return {result: VBResults.retry, reason: VBReasons.inactivehoney}
            	}
			case youDied: ; retry field
				nm_endWalk()
            	return {result: VBResults.retry, reason: VBReasons.youDied}
		}
    }
    nm_endWalk()
    return { result: 0 }
}

SearchforVB(movement, field){
	static inactiveHoney := 0
	vic := WalkwithVBCheck(movement)
	switch vic.result {
		case VBResults.found: ; VB found bitmap found
			return nm_killVB(field)
		case VBResults.dead: ; VB dead bitmap found BEFORE VB found bitmap
			nm_setStatus("Detected", "Vicious Bee - Killed")
			vic.reason := VBReasons.otherPlayer
		case VBResults.retry: ; retry field: inactive honey/died
			if (vic.reason = VBReasons.inactivehoney) {
				if (++inactiveHoney < 5) {
					inactiveHoney := 0
					nm_setStatus("Warning", "Vicious Bee — Inactive Honey — Retrying")
				} else {
					; don't retry yet: not enough inactive honey triggers
					vic.result := 0
				}
			}
	}

	return vic
}

nm_killVB(field) {
	global state:="Attacking", attackingVB := 1
	nm_setStatus("Attacking", "Vicious Bee (" field ")")

	battlepattern :=
	(
		nm_Walk(4, FwdKey) "
		Sleep 1000
		" nm_Walk(4, RightKey) "
		Sleep 1000
		" nm_Walk(4, BackKey) "
		Sleep 1000
		" nm_Walk(4, LeftKey)
	)

	while nowUnix()-VBfieldStart <= 300 { ; 5 minute timeout
		switch (vic := WalkwithVBCheck(battlepattern, false)).result {
			case VBResults.retry:
				nm_setStatus("Retrying", "Vicious Bee (" field ")")
				return vic
			case VBResults.dead:
				nm_setStatus("Killed", "Vicious Bee (" field ")")
				attackingVB := 0
				return {result: VBResults.success, reason: VBReasons.killed}
		}
	}
	nm_setStatus("Aborting", "Vicious Bee - Timeout")
	attackingVB := 0
	return {result: VBResults.failed, reason: VBReasons.timeout}
}

nm_VBCheck() {
	static LastRan := 0
	GetRobloxClientPos()
	offsetY := GetYOffset()
	if (nowUnix()-LastRan>=40) { ; chat translucent after 3 seconds, text dissapears after 40 seconds
		if !GetKeyState("F14")
			nm_OpenChat()
		else
			MouseMove(windowX + windowWidth - 22, windowY + offsetY + 60), MouseMove(windowX+350, windowY+offsetY+100)
		sleep 50
		LastRan := nowUnix()
	}

	pBMScreen := Gdip_BitmapFromScreen(windowX + windowWidth - 8 - (windowWidth>=1195 ? 475 : windowWidth/2.5) "|" windowY+offsetY+40 "|" (windowWidth>=1195 ? 475 : windowWidth/2.5) "|" (windowHeight>=1156 ? 334 : windowHeight/3.464))
    
	for , bitmap in bitmaps["viciousbee"]["dead"] {
        if Gdip_ImageSearch(pBMScreen, bitmap,,,,,, 5) {
            Gdip_DisposeImage(pBMScreen)
            return { result: VBResults.dead }
        }
    }
    for , bitmap in bitmaps["viciousbee"]["found"] {
        if Gdip_ImageSearch(pBMScreen, bitmap,,,,,, 5) {
            Gdip_DisposeImage(pBMScreen)
            return { result: VBResults.found }
        }
    }
    Gdip_DisposeImage(pBMScreen)
    return { result: 0 }
}
