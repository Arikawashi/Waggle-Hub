; ============================================================================
;  Waggle Engine: gathering and converting. Going to a field and gathering with a pattern, loot, the sprinkler, drift and off-the-field checks, and converting at the hive.
;  Moved out of core\waggle_engine.ahk unchanged on 2026-12-19 (function definitions only; they use the same
;  global variables as before). Included at the end of waggle_engine.ahk.
;  GPL-3.0: this code started in an earlier GPL-3.0 macro; its copyright and credits are in THIRD_PARTY_NOTICES.md.
; ============================================================================

nm_GoGather(){
	global WaggleTrialPatterns, WaggleTrialTrips, WaggleTrialDone ; [Waggle] pattern trial
	global youDied
		, TCFBKey, AFCFBKey, TCLRKey, AFCLRKey, FwdKey, LeftKey, BackKey, RightKey, RotLeft, RotRight, SC_E, KeyDelay
		, MoveMethod
		, CurrentFieldNum
		, objective
		, BackpackPercentFiltered
		, MicroConverterKey
		, WhirligigKey, PFieldBoosted, GlitterKey, GatherFieldBoosted, GatherFieldBoostedStart, LastGlitter, PMondoGuidComplete, LastGuid, PMondoGuid, PFieldGuidExtend, PFieldGuidExtendMins, PFieldBoostExtend, PPopStarExtend, HasPopStar, PopStarActive, FieldGuidDetected, ConvertGatherFlag
		, LastWhirligig
		, BoostChaserCheck, LastBlueBoost, LastRedBoost, LastMountainBoost, FieldBooster3, FieldBooster2, FieldBooster1, FieldDefault, LastMicroConverter, HiveConfirmed
		, FieldName1, FieldPattern1, FieldPatternSize1, FieldPatternReps1, FieldPatternShift1, FieldPatternInvertFB1, FieldPatternInvertLR1, FieldUntilMins1, FieldUntilPack1, FieldReturnType1, FieldSprinklerLoc1, FieldSprinklerDist1, FieldRotateDirection1, FieldRotateTimes1, FieldDriftCheck1
		, FieldName2, FieldPattern2, FieldPatternSize2, FieldPatternReps2, FieldPatternShift2, FieldPatternInvertFB2, FieldPatternInvertLR2, FieldUntilMins2, FieldUntilPack2, FieldReturnType2, FieldSprinklerLoc2, FieldSprinklerDist2, FieldRotateDirection2, FieldRotateTimes2, FieldDriftCheck2
		, FieldName3, FieldPattern3, FieldPatternSize3, FieldPatternReps3, FieldPatternShift3, FieldPatternInvertFB3, FieldPatternInvertLR3, FieldUntilMins3, FieldUntilPack3, FieldReturnType3, FieldSprinklerLoc3, FieldSprinklerDist3, FieldRotateDirection3, FieldRotateTimes3, FieldDriftCheck3
		, FieldName, FieldPattern, FieldPatternSize, FieldPatternReps, FieldPatternShift, FieldPatternInvertFB, FieldPatternInvertLR, FieldUntilMins, FieldUntilPack, FieldReturnType, FieldSprinklerLoc, FieldSprinklerDist, FieldRotateDirection, FieldRotateTimes, FieldDriftCheck
		, MondoBuffCheck, MondoAction, LastMondoBuff
		, PlanterMode, gotoPlanterField, MPlanterGatherA, MPlanterGather1, MPlanterGather2, MPlanterGather3, LastPlanterGatherSlot, MPlanterHold1, MPlanterHold2, MPlanterHold3, PlanterField1, PlanterField2, PlanterField3, PlanterHarvestTime1, PlanterHarvestTime2, PlanterHarvestTime3
		, QuestLadybugs, QuestRhinoBeetles, QuestSpider, QuestMantis, QuestScorpions, QuestWerewolf
		, GatherStartTime, TotalGatherTime, SessionGatherTime, ConvertStartTime, TotalConvertTime, SessionConvertTime
		, GameFrozenCounter
		, BlackQuestCheck, BrownQuestCheck, BuckoQuestCheck, RileyQuestCheck, PolarQuestCheck
		, BlackQuestComplete, BrownQuestComplete, BuckoQuestComplete, RileyQuestComplete, PolarQuestComplete

	; [Waggle] don't go out while Roblox is on a tall screen: the walk back would miss the hive
	if WaggleWaitForWideScreen("gathering")
		return
	;VICIOUS BEE
	if nm_NightInterrupt()
		return
	;MONDO
	if nm_MondoInterrupt()
		return
	if !(nm_GatherBoostInterrupt()){
		;BUGS GatherInterruptCheck
		if nm_BugrunInterrupt()
			return
		;BEESMAS GatherInterruptCheck
		if nm_BeesmasInterrupt()
			return
		;Memory Match
		if nm_MemoryMatchInterrupt()
			return
	}
	utc_min := FormatTime(A_NowUTC, "m")
	if(CurrentField="mountain top" && (utc_min>=0 && utc_min<15)) ;mondo dangerzone! skip over this field if possible
		nm_currentFieldDown()
	;FIELD OVERRIDES
	global fieldOverrideReason:="None"
	loop 1 {
		;boosted field override
		if(BoostChaserCheck){

			BoostChaserField:="None"
			blueBoosterFields		:=Map("PineTreeBoosterCheck","Pine Tree", "BambooBoosterCheck","Bamboo", "BlueFlowerBoosterCheck","Blue Flower", "StumpBoosterCheck","Stump")
			redBoosterFields		:=Map("RoseBoosterCheck","Rose", "StrawberryBoosterCheck","Strawberry", "MushroomBoosterCheck","Mushroom", "PepperBoosterCheck","Pepper")
			mountainBoosterfields	:=Map("CactusBoosterCheck","Cactus", "PumpkinBoosterCheck","Pumpkin", "PineappleBoosterCheck","Pineapple", "SpiderBoosterCheck","Spider", "CloverBoosterCheck","Clover", "DandelionBoosterCheck","Dandelion", "SunflowerBoosterCheck","Sunflower")
			coconutBoosterfields	:=Map("CoconutBoosterCheck","Coconut")
			otherFields				:=["Mountain Top"]

			loop 1 {
				for i, location in ["blue", "mountain", "red", "coconut"] {
					for k, v in %location%BoosterFields {
						if((nm_fieldBoostCheck(v, 1)) && (%k%)) {
							BoostChaserField:=v
							break
						}
					}
				}
				if(BoostChaserField!="none")
					break
				;other
				for key, value in otherFields {
					if(nm_fieldBoostCheck(value, 1)) {
						BoostChaserField:=value
						break
					}
				}
			}
			;set field override
			if(BoostChaserField!="none") {
				fieldOverrideReason:="Boost"
				FieldName:=BoostChaserField
				FieldPattern:=FieldDefault[BoostChaserField]["pattern"]
				FieldPatternSize:=FieldDefault[BoostChaserField]["size"]
				FieldPatternReps:=FieldDefault[BoostChaserField]["width"]
				FieldPatternShift:=FieldDefault[BoostChaserField]["shiftlock"]
				FieldPatternInvertFB:=FieldDefault[BoostChaserField]["invertFB"]
				FieldPatternInvertLR:=FieldDefault[BoostChaserField]["invertLR"]
				FieldUntilMins:=FieldDefault[BoostChaserField]["gathertime"]
				FieldUntilPack:=FieldDefault[BoostChaserField]["percent"]
				FieldReturnType:=FieldDefault[BoostChaserField]["convert"]
				FieldSprinklerLoc:=FieldDefault[BoostChaserField]["sprinkler"]
				FieldSprinklerDist:=FieldDefault[BoostChaserField]["distance"]
				FieldRotateDirection:=FieldDefault[BoostChaserField]["camera"]
				FieldRotateTimes:=FieldDefault[BoostChaserField]["turns"]
				FieldDriftCheck:=FieldDefault[BoostChaserField]["drift"]
				;start boosted timer here
				if ((nowUnix()-GatherFieldBoostedStart>900) && (nowUnix()-LastGlitter>900)) {
					GatherFieldBoostedStart:=nowUnix()
				}
				break
			}
		}
		;questing override
		if((BlackQuestCheck || BrownQuestCheck || BuckoQuestCheck || RileyQuestCheck || PolarQuestCheck) && (QuestGatherField && QuestGatherField!="None")){
			fieldOverrideReason:="Quest"
			thisfield:=QuestGatherField
			if(QuestGatherField=FieldName1) {
				FieldName:=QuestGatherField
				FieldPattern:=FieldPattern1
				FieldPatternSize:=FieldPatternSize1
				FieldPatternReps:=FieldPatternReps1
				FieldPatternShift:=FieldPatternShift1
				FieldPatternInvertFB:=FieldPatternInvertFB1
				FieldPatternInvertLR:=FieldPatternInvertLR1
				FieldUntilMins:=FieldUntilMins1
				FieldUntilPack:=FieldUntilPack1
				FieldReturnType:=QuestGatherReturnBy
				FieldRotateDirection:=FieldRotateDirection1
				FieldRotateTimes:=FieldRotateTimes1
				FieldSprinklerLoc:=FieldSprinklerLoc1
				FieldSprinklerDist:=FieldSprinklerDist1
				FieldDriftCheck:=FieldDriftCheck1
			} else {
				FieldName:=QuestGatherField
				FieldPattern:=FieldDefault[QuestGatherField]["pattern"]
				FieldPatternSize:=FieldDefault[QuestGatherField]["size"]
				FieldPatternReps:=FieldDefault[QuestGatherField]["width"]
				FieldPatternShift:=FieldDefault[QuestGatherField]["shiftlock"]
				FieldPatternInvertFB:=FieldDefault[QuestGatherField]["invertFB"]
				FieldPatternInvertLR:=FieldDefault[QuestGatherField]["invertLR"]
				FieldUntilMins:=QuestGatherMins
				FieldUntilPack:=FieldDefault[QuestGatherField]["percent"]
				FieldReturnType:=QuestGatherReturnBy
				FieldSprinklerLoc:=FieldDefault[QuestGatherField]["sprinkler"]
				FieldSprinklerDist:=FieldDefault[QuestGatherField]["distance"]
				FieldRotateDirection:=FieldDefault[QuestGatherField]["camera"]
				FieldRotateTimes:=FieldDefault[QuestGatherField]["turns"]
				FieldDriftCheck:=FieldDefault[QuestGatherField]["drift"]
			}
			break
		}
		;Gather in manual planters field override

		if((MPlanterGatherA) && (PlanterMode = 1)) {

			; define available planter gather slots/fields: selected by user for planter gather, with planter in field, and not 'holding at full grown'
			(eligible := []).Length := 3
			Loop 3 {
				if((MPlanterGather%A_Index%) && (PlanterField%A_Index% != "None") && (!MPlanterHold%A_Index%))
					eligible[A_Index] := planterField%A_Index%
			}

			if !(LastPlanterGatherSlot ~= "^(1|2|3)$")
				LastPlanterGatherSlot := 3

			; if at least one slot is available for planter gather, proceed, else revert to gather tab
			if (eligible.Has(1) || eligible.Has(2) || eligible.Has(3)) {

				; find next eligible field and slot
				if 		((eligible.Has(1)) && (((LastPlanterGatherSlot=1) && (!eligible.Has(2)) && (!eligible.Has(3))) || ((LastPlanterGatherSlot=2) && (!eligible.Has(3))) || (LastPlanterGatherSlot=3)))
						{
						LastPlanterGatherSlot:= 1
						field := PlanterField1
						}
				else if ((eligible.Has(2)) && (((LastPlanterGatherSlot=2) && (!eligible.Has(3)) && (!eligible.Has(1))) || ((LastPlanterGatherSlot=3) && (!eligible.Has(1))) || (LastPlanterGatherSlot=1)))
						{
						LastPlanterGatherSlot:= 2
						field := PlanterField2
						}
				else if ((eligible.Has(3)) && (((LastPlanterGatherSlot=3) && (!eligible.Has(1)) && (!eligible.Has(2))) || ((LastPlanterGatherSlot=1) && (!eligible.Has(2))) || (LastPlanterGatherSlot=2)))
						{
						LastPlanterGatherSlot:= 3
						field := PlanterField3
						}

				; set gather field and settings
				fieldOverrideReason:="Manual Planter"
				FieldName:=field
				FieldPattern:=FieldDefault[FieldName]["pattern"]
				FieldPatternSize:=FieldDefault[FieldName]["size"]
				FieldPatternReps:=FieldDefault[FieldName]["width"]
				FieldPatternShift:=FieldDefault[FieldName]["shiftlock"]
				FieldPatternInvertFB:=FieldDefault[FieldName]["invertFB"]
				FieldPatternInvertLR:=FieldDefault[FieldName]["invertLR"]
				FieldUntilMins:=FieldDefault[FieldName]["gathertime"]
				FieldUntilPack:=FieldDefault[FieldName]["percent"]
				FieldReturnType:=FieldDefault[FieldName]["convert"]
				FieldSprinklerLoc:=FieldDefault[FieldName]["sprinkler"]
				FieldSprinklerDist:=FieldDefault[FieldName]["distance"]
				FieldRotateDirection:=FieldDefault[FieldName]["camera"]
				FieldRotateTimes:=FieldDefault[FieldName]["turns"]
				FieldDriftCheck:=FieldDefault[FieldName]["drift"]
				MPlanterGatherDetectionTime:=0

				; write currentfield to file as LastPlanterGatherSlot, to read on next loop
				IniWrite LastPlanterGatherSlot, "settings\wh_config.ini", "Planters", "LastPlanterGatherSlot"

				break
			}

		}

		;Gather in planters+ field override
		if((gotoPlanterField) && (PlanterMode = 2)){
			Loop 3{
				inverseIndex:=(4-A_Index)
				If(PlanterField%inverseIndex%="dandelion" || PlanterField%inverseIndex%="sunflower" || PlanterField%inverseIndex%="mushroom" || PlanterField%inverseIndex%="blue flower" || PlanterField%inverseIndex%="clover" || PlanterField%inverseIndex%="strawberry" || PlanterField%inverseIndex%="spider" || PlanterField%inverseIndex%="bamboo" || PlanterField%inverseIndex%="pineapple" || PlanterField%inverseIndex%="stump" || PlanterField%inverseIndex%="cactus" || PlanterField%inverseIndex%="pumpkin" || PlanterField%inverseIndex%="pine tree" || PlanterField%inverseIndex%="rose" || PlanterField%inverseIndex%="mountain top" || PlanterField%inverseIndex%="pepper" || PlanterField%inverseIndex%="coconut"){
					fieldOverrideReason:="Planter"
					FieldName:=PlanterField%inverseIndex%
					FieldPattern:=FieldDefault[FieldName]["pattern"]
					FieldPatternSize:=FieldDefault[FieldName]["size"]
					FieldPatternReps:=FieldDefault[FieldName]["width"]
					FieldPatternShift:=FieldDefault[FieldName]["shiftlock"]
					FieldPatternInvertFB:=FieldDefault[FieldName]["invertFB"]
					FieldPatternInvertLR:=FieldDefault[FieldName]["invertLR"]
					FieldUntilMins:=FieldDefault[FieldName]["gathertime"]
					FieldUntilPack:=FieldDefault[FieldName]["percent"]
					FieldReturnType:=FieldDefault[FieldName]["convert"]
					FieldSprinklerLoc:=FieldDefault[FieldName]["sprinkler"]
					FieldSprinklerDist:=FieldDefault[FieldName]["distance"]
					FieldRotateDirection:=FieldDefault[FieldName]["camera"]
					FieldRotateTimes:=FieldDefault[FieldName]["turns"]
					FieldDriftCheck:=FieldDefault[FieldName]["drift"]
					break 2
				}
			}
		}
		FieldName:=FieldName%CurrentFieldNum%
		FieldPattern:=FieldPattern%CurrentFieldNum%
		FieldPatternSize:=FieldPatternSize%CurrentFieldNum%
		FieldPatternReps:=FieldPatternReps%CurrentFieldNum%
		FieldPatternShift:=FieldPatternShift%CurrentFieldNum%
		FieldPatternInvertFB:=FieldPatternInvertFB%CurrentFieldNum%
		FieldPatternInvertLR:=FieldPatternInvertLR%CurrentFieldNum%
		FieldUntilMins:=FieldUntilMins%CurrentFieldNum%
		FieldUntilPack:=FieldUntilPack%CurrentFieldNum%
		FieldReturnType:=FieldReturnType%CurrentFieldNum%
		FieldSprinklerLoc:=FieldSprinklerLoc%CurrentFieldNum%
		FieldSprinklerDist:=FieldSprinklerDist%CurrentFieldNum%
		FieldRotateDirection:=FieldRotateDirection%CurrentFieldNum%
		FieldRotateTimes:=FieldRotateTimes%CurrentFieldNum%
		FieldDriftCheck:=FieldDriftCheck%CurrentFieldNum%
		; [Waggle] pattern trial: on field 1, take turns with the listed patterns (one each trip, round and round)
		; until each has had WaggleTrialTrips trips. The hub's Pattern results compares them; nothing else changes.
		global WaggleTrialPending
		if (CurrentFieldNum = 1 && Trim(WaggleTrialPatterns) != "") {
			trial := []
			for p in StrSplit(WaggleTrialPatterns, ",", " `t")
				if (p != "")
					trial.Push(p)
			if (trial.Length && WaggleTrialDone < trial.Length * Max(1, WaggleTrialTrips)) {
				FieldPattern := trial[Mod(WaggleTrialDone, trial.Length) + 1]
				; [Waggle] counted when the trip ends (see "set gather ended status"): a run stopped before or during
				; gathering used to use up a trial trip (2026-12-16: 2 of 4 trips were stopped runs)
				WaggleTrialPending := 1
				nm_setStatus("Waggle", "Pattern trial " WaggleTrialDone + 1 "/" trial.Length * Max(1, WaggleTrialTrips) ": " FieldPattern)
			}
		}
	}
	nm_updateAction("Gather")
	;close all menus
	wh_OpenMenu()
	;reset
	if(fieldOverrideReason="None" || fieldOverrideReason="Boost") {
		nm_Reset(2)
		;check if gathering field is boosted
		blueBoosterFields:=["Pine Tree", "Bamboo", "Blue Flower", "Stump"]
		redBoosterFields:=["Rose", "Strawberry", "Mushroom", "Pepper"]
		mountainBoosterfields:=["Cactus", "Pumpkin", "Pineapple", "Spider", "Clover", "Dandelion", "Sunflower"]
		otherFields:=["Coconut", "Mountain Top"]
		loop 1 {
			GatherFieldBoosted:=0
			;blue
			for key, value in blueBoosterFields {
				if(nm_fieldBoostCheck(value, 3) && FieldName=value) {
					if((nowUnix()-GatherFieldBoostedStart)>2700 && nm_fieldBoostCheck(value, 0)) {
						GatherFieldBoostedStart:=nowUnix()
					}
					if((nowUnix()-GatherFieldBoostedStart)<1800) {
						GatherFieldBoosted:=1
						break
					}
				}
			}
			if(GatherFieldBoosted)
				break
			;mountain
			for key, value in mountainBoosterFields {
				if(nm_fieldBoostCheck(value, 3) && FieldName=value) {
					if((nowUnix()-GatherFieldBoostedStart)>2700  && nm_fieldBoostCheck(value, 0)) {
						GatherFieldBoostedStart:=nowUnix()
					}
					if((nowUnix()-GatherFieldBoostedStart)<1800) {
						GatherFieldBoosted:=1
						break
					}
				}
			}
			if(GatherFieldBoosted)
				break
			;red
			for key, value in redBoosterFields {
				if(nm_fieldBoostCheck(value, 3) && FieldName=value) {
					if((nowUnix()-GatherFieldBoostedStart)>2700  && nm_fieldBoostCheck(value, 0)) {
						GatherFieldBoostedStart:=nowUnix()
					}
					if((nowUnix()-GatherFieldBoostedStart)<1800) {
						GatherFieldBoosted:=1
						break
					}
				}
			}
			if(GatherFieldBoosted)
				break
			;other
			for key, value in otherFields {
				if(nm_fieldBoostCheck(value, 1) && FieldName=value) {
					if((nowUnix()-GatherFieldBoostedStart)>2700 && nm_fieldBoostCheck(value, 0)) {
						GatherFieldBoostedStart:=nowUnix()
					}
					if((nowUnix()-GatherFieldBoostedStart)<1800) {
						GatherFieldBoosted:=1
						break
					}
				}
			}
		}
	} else {
		nm_Reset()
	}
	nm_setStatus("Traveling", FieldName)
	;go to field
	nm_gotoField(FieldName)
	nm_autoFieldBoost(FieldName)
	nm_fieldBoostGlitter()
	nm_PlanterTimeUpdate(FieldName)
	field_limit := DurationFromSeconds(FieldUntilMins*60, "mm:ss")
	ConvertGatherFlag := 1
	if(fieldOverrideReason="None") {
		nm_setStatus("Gathering", FieldName (GatherFieldBoosted ? " - Boosted" : "") "`nLimit " field_limit " - " FieldPattern " - " FieldPatternSize " - " FieldSprinklerLoc " " FieldSprinklerDist)
	} else if(fieldOverrideReason="Quest") {
		if ((RotateQuest = "Polar") || (RotateQuest = "Black"))
			ConvertGatherFlag := 0
		if (IsSet(RotateQuest) && (%RotateQuest%QuestCheck = 1))
			nm_%RotateQuest%QuestProg()
		nm_setStatus("Gathering", RotateQuest . " " . fieldOverrideReason . " - " . FieldName "`nLimit " field_limit " - " FieldPattern " - " FieldPatternSize " - " FieldSprinklerLoc " " FieldSprinklerDist)
	} else {
		nm_setStatus("Gathering", fieldOverrideReason . " - " . FieldName "`nLimit " field_limit " - " FieldPattern " - " FieldPatternSize " - " FieldSprinklerLoc " " FieldSprinklerDist)
	}
	;set sprinkler
	nm_setSprinkler(FieldName, FieldSprinklerLoc, FieldSprinklerDist)
	;rotate
	if (FieldRotateDirection != "None") {
		direction:=FieldRotateDirection
		sendinput "{" Rot%direction% " " FieldRotateTimes "}"
	}
	;determine if facing corner
	FacingFieldCorner:=0
	if((FieldName="pine tree" && ((FieldSprinklerLoc="upper" || FieldSprinklerLoc="upper left") && FieldRotateDirection="left" && FieldRotateTimes=1)) || ((FieldName="pineapple" && (FieldSprinklerLoc="upper left" && FieldRotateDirection="left" && FieldRotateTimes=1))) || (FieldName="spider" && ((FieldSprinklerLoc="upper" || FieldSprinklerLoc="upper left") && FieldRotateDirection="left" && FieldRotateTimes=1))) {
		FacingFieldCorner:=1
	}
	;set direction keys
	;foward/back
	if(FieldPatternInvertFB){
		TCFBKey:=BackKey
		AFCFBKey:=FwdKey
	} else {
		TCFBKey:=FwdKey
		AFCFBKey:=BackKey
	}
	if(FieldPatternInvertLR){
		TCLRKey:=RightKey
		AFCLRKey:=LeftKey
	} else {
		TCLRKey:=LeftKey
		AFCLRKey:=RightKey
	}
	;set FDC switch
	FDCEnabled := (FieldDriftCheck && (FieldPattern != "Stationary"))

	;gather loop
	hwnd := GetRobloxHWND()
	offsetY := GetYOffset(hwnd)
	GetRobloxClientPos(hwnd)
	MouseMove windowX+350, windowY+offsetY+100
	inactiveHoney:=0
	bypass:=0
	interruptReason := ""
	wagBag := -1, wagBagAt := nowUnix() ; [Waggle] stuck detection: last bag value and when it last changed
	GatherStartTime:=gatherStart:=nowUnix()
	if(FieldPatternShift) {
		nm_setShiftLock(1)
	}
	while(((nowUnix()-gatherStart)<(FieldUntilMins*60)) || (PFieldBoosted && (nowUnix()-GatherFieldBoostedStart)<840) || (PFieldBoostExtend && (nowUnix()-GatherFieldBoostedStart)<1800 && (nowUnix()-LastGlitter)<900) || (PFieldGuidExtend && FieldGuidDetected && (nowUnix()-gatherStart)<(FieldUntilMins*60+PFieldGuidExtend*60) && (nowUnix()-GatherFieldBoostedStart)>900 && (nowUnix()-LastGlitter)>900) || (PPopStarExtend && HasPopStar && PopStarActive)){
		if !fieldPatternShift
			MouseMove windowX+350, windowY+GetYOffset()+100
		if(!DisableToolUse)
			Click "Down"
		nm_gather(FieldPattern, A_Index, FieldPatternSize, FieldPatternReps, FacingFieldCorner)

		while ((GetKeyState("F14") && (A_Index <= 3600)) || (A_Index = 1)) { ; timeout 3m
			;use glitter
			if (Mod(A_Index, 20) = 1) { ; every 1s
				if(PFieldBoosted && (nowUnix()-GatherFieldBoostedStart)>525 && (nowUnix()-GatherFieldBoostedStart)<900 && (nowUnix()-LastGlitter)>900 && GlitterKey!="none" && fieldOverrideReason="None") { ;between 9 and 15 mins (-minus an extra 15 seconds)
					Send "{" GlitterKey "}"
					LastGlitter:=nowUnix()
					IniWrite LastGlitter, "settings\wh_config.ini", "Boost", "LastGlitter"
				}
				nm_autoFieldBoost(FieldName)
				nm_fieldBoostGlitter()
			}

			;high priority interrupts
			if (Mod(A_Index, 5) = 1) { ; every 250ms
				if DisconnectCheck() {
					interruptReason := "Disconnect"
					break
				}
				if youDied {
					interruptReason := "You Died!"
					break
				}
				if nm_NightInterrupt() {
					interruptReason := "Night"
					break
				}
			}
			if (Mod(A_Index, 20) = 1) { ; every 1s
				;full backpack
				if (BackpackPercentFiltered>=(FieldUntilPack-2)) {
					if((BackpackPercentFiltered>=(FieldUntilPack < 90 ? 98 : FieldUntilPack-2)) && ((nowUnix()-LastMicroConverter)>30) && ((MicroConverterKey!="none" && !PFieldBoosted) || (MicroConverterKey!="none" && PFieldBoosted && GatherFieldBoosted))) { ;30 seconds cooldown
						Send "{" MicroConverterKey "}"
						LastMicroConverter:=nowUnix()
						IniWrite LastMicroConverter, "settings\wh_config.ini", "Boost", "LastMicroConverter"
					} else if ((nowUnix()-LastMicroConverter)>10) {
						interruptReason := "Backpack exceeds " .  FieldUntilPack . " percent"
						;use glitter early if boosted and close to glitter time
						if(PFieldBoosted && (nowUnix()-GatherFieldBoostedStart)>600 && (nowUnix()-GatherFieldBoostedStart)<900 && (nowUnix()-LastGlitter)>900 && GlitterKey!="none" && (fieldOverrideReason="None" || fieldOverrideReason="Boost")){ ;between 10 and 15 mins
							Send "{" GlitterKey "}"
							LastGlitter:=nowUnix()
							IniWrite LastGlitter, "settings\wh_config.ini", "Boost", "LastGlitter"
						}
						break
					}
				}
				;inactive honey
				if (BackpackPercentFiltered<FieldUntilPack) {
					inactiveHoney := (nm_activeHoney() = 0) ? inactiveHoney + 1 : 0
					if (inactiveHoney>30) {
						interruptReason := "Inactive Honey"
						GameFrozenCounter++
						break
					}
				}
				; [Waggle] stuck detection: the bag has not grown for 4 minutes while below the limit (character left the field or is stuck)
				if (BackpackPercentFiltered != wagBag) {
					wagBag := BackpackPercentFiltered, wagBagAt := nowUnix()
				} else if ((BackpackPercentFiltered < FieldUntilPack-2) && ((nowUnix()-wagBagAt) > 240)) {
					interruptReason := "Stuck: bag unchanged for 4 min"
					WaggleHiveShot("stuck") ; [Waggle]
					if (WaggleStuckRow(1) >= 2) ; [Waggle] two stuck gathers in a row: restart Roblox at the next reset
						GameFrozenCounter := 3, WaggleStuckRow(0)
					break
				}
				;boost is over
				if (fieldOverrideReason="Boost" && (nowUnix()-GatherFieldBoostedStart>900) && (nowUnix()-LastGlitter>900)) {
					interruptReason := "Boost Over"
					break
				}
				;mondo
				if nm_MondoInterrupt(){
					interruptReason := "Mondo"
					if (PMondoGuidComplete)
						PMondoGuidComplete:=0
					break
				}
			}
			if (Mod(A_Index, 100) = 1) { ; every 5s
				;quest interrupts
				if ((fieldOverrideReason="Quest") && IsSet(RotateQuest) && (%RotateQuest%QuestCheck = 1)) {
					nm_%RotateQuest%QuestProg()
					if(FieldPatternShift) {
						nm_setShiftLock(1)
					}
					;interrupt if
					if (thisfield!=QuestGatherField || %RotateQuest%QuestComplete){ ;change fields or this field is complete
						interruptReason := "Next Quest Step"
						break
					}
				}
			}

			;low priority interrupts
			if (Mod(A_Index, 20) = 1) {
				;continue if boosted
				if nm_GatherBoostInterrupt()
					continue
				;Manual planter gather interrupt
				if ((fieldOverrideReason="Manual Planter") && (PlanterMode = 1) && (MPlanterGatherA)) {
					;update current field planter progress every 2 minutes during planter gather
					If ((nowUnix()-MPlanterGatherDetectionTime)>120) {
						nm_PlanterTimeUpdate(FieldName, 0)
						MPlanterGatherDetectionTime := nowUnix()
					}
					;interrupt if
					if (((nowUnix() >= PlanterHarvestTime1) && (eligible.Has(1))) || ((nowUnix() >= PlanterHarvestTime2) && (eligible.Has(2))) || ((nowUnix() >= PlanterHarvestTime3) && (eligible.Has(3)))) {
						interruptReason := "Planter Harvest"
						break
					}
				}
				if nm_BugrunInterrupt() {
					interruptReason := "Kill Bugs"
					break
				}
				if nm_BeesmasInterrupt() {
					interruptReason := "Beesmas Machine"
					break
				}
				if nm_MemoryMatchInterrupt() {
					interruptReason := "Memory Match"
					break
				}
			}
			Sleep 50
		}

		Click "Up"
		if interruptReason {
			bypass := (interruptReason ~= "i)Disconnect|You Died!|Night|Inactive Honey|Stuck") ; [Waggle] a stuck character resets instead of walking back
			if (!bypass && InStr(patterns[FieldPattern], ";@NoInterrupt"))
				KeyWait "F14", "T180 L"
			break
		}
		(FDCEnabled) && nm_fieldDriftCompensation()
	}
	nm_endWalk()
	; [Waggle] the bag can fill in the middle of a pattern, and the walk back starts from wherever that is: on
	; 2026-12-16 a trip with the wide Lines pattern walked back to the Noob Shop instead of the hive. Go back to the
	; sprinkler first (the engine's own drift compensation, which otherwise only runs at the end of a pattern).
	if (FDCEnabled && (FieldReturnType = "walk") && !(interruptReason ~= "i)Disconnect|You Died!|Night|Inactive Honey|Stuck"))
		nm_fieldDriftCompensation()

	; set gather ended status
	gatherDuration := DurationFromSeconds(nowUnix()-gatherStart, "mm:ss")
	; [Waggle] a pattern trial trip counts once it gathered for at least a minute
	global WaggleTrialPending
	if (IsSet(WaggleTrialPending) && WaggleTrialPending) {
		WaggleTrialPending := 0
		if ((nowUnix() - gatherStart) >= 60) {
			WaggleTrialDone += 1
			IniWrite WaggleTrialDone, "settings\wh_config.ini", "Gather", "WaggleTrialDone"
		}
	}
	(interruptReason != "Stuck: bag unchanged for 4 min") && WaggleStuckRow(0) ; [Waggle] any other end breaks the stuck run
	nm_setStatus("Gathering", "Ended`nTime " gatherDuration " - " (interruptReason ? (InStr(interruptReason, "Backpack exceeds") ? "Bag Limit" : interruptReason) : "Time Limit") " - Return: " FieldReturnType)

	if(GatherStartTime) {
		TotalGatherTime:=TotalGatherTime+(nowUnix()-GatherStartTime)
		SessionGatherTime:=SessionGatherTime+(nowUnix()-GatherStartTime)
	}
	GatherStartTime:=0
	nm_setShiftLock(0)
	if(bypass = 0){
		;rotate back
		if (FieldRotateDirection != "None") {
			direction:=(FieldRotateDirection = "left") ? "right" : "left"
			sendinput "{" Rot%direction% " " FieldRotateTimes "}"
		}
		;close quest log if necessary
		wh_OpenMenu()
		;check any planter progress
		nm_PlanterTimeUpdate(FieldName)
		;whirligig
		if (WhirligigKey!="None" && (nowUnix()-LastWhirligig)>180
		&& (!PFieldBoosted || (PFieldBoosted && GatherFieldBoosted))){
			WhirligigReturn()
		} else if(FieldReturnType="walk") { ;walk back
			nm_walkFrom(FieldName)
			DisconnectCheck()
			;Honey Wreath
			if BeesmasActive && ((interruptReason = "") || InStr(interruptReason, "Backpack exceeds"))
				nm_Wreath()
			nm_findHiveSlot()
		} ;reset back otherwise
	}
	nm_currentFieldDown()
	utc_min := FormatTime(A_NowUTC, "m")
	if(CurrentField="mountain top" && (utc_min>=0 && utc_min<15)) ;mondo dangerzone! skip over this field if possible
		nm_currentFieldDown()

	WhirligigReturn(){
		pBMScreen := Gdip_BitmapFromScreen(WindowX+WindowWidth*0.5-260 "|" WindowY+WindowHeight-101 "|" 75*7 "|" 66) ;hotbar
		if (Gdip_ImageSearch(pBMScreen,bitmaps["whirligigslot"], , , , , , 10, ,3) = 1) {
			Gdip_DisposeImage(pBMScreen)
			Send "{" WhirligigKey "}"
			sleep(2000) ; make sure the player is on the ground

			Send "{ " RotDown " 10}{ " RotUp " 7}{" ZoomIn " 10}"

			if !nm_SetHiveCameraDirection(1)
				nm_setStatus("Warning", "Unable to confirm hive!")
			
			LastWhirligig:=nowUnix()
			IniWrite LastWhirligig, "settings\wh_config.ini", "Boost", "LastWhirligig"
			nm_convert() ;convert all pollen, then reset if needed.
		} else {
			nm_setStatus("Warning", "No Whirligigs")
			Gdip_DisposeImage(pBMScreen)
		}
	}
}

nm_gather(pattern, index, patternsize:="M", reps:=1, facingcorner:=0){
	if !patterns.Has(pattern) {
		global FieldPattern
		nm_setStatus("Error", "Pattern '" pattern "' does not exist!`nChanged back to '" (FieldPattern := pattern := StandardFieldDefault[FieldName]["pattern"]) "'")
		IniWrite FieldDefault[FieldName]["pattern"] := pattern, "settings\field_config.ini", FieldName, "pattern"
	}

	size := (patternsize="XS") ? 0.25
		: (patternsize="S") ? 0.5
		: (patternsize="L") ? 1.5
		: (patternsize="XL") ? 2
		: 1 ; medium (default)

	DetectHiddenWindows 1
	if ((index = 1) || !WinExist("ahk_class AutoHotkey ahk_pid " currentWalk.pid))
		nm_createWalk(patterns[pattern], "pattern",
			(
			'
			size:=' size '
			reps:=' reps '
			facingcorner:=' facingcorner '

			FieldName:="' FieldName '"
			FieldPattern:="' FieldPattern '"
			FieldPatternSize:="' FieldPatternSize '"
			FieldPatternReps:=' FieldPatternReps '
			FieldPatternShift:=' FieldPatternShift '
			FieldPatternInvertFB:=' FieldPatternInvertFB '
			FieldPatternInvertLR:=' FieldPatternInvertLR '
			FieldUntilMins:=' FieldUntilMins '
			FieldUntilPack:=' FieldUntilPack '
			FieldReturnType:="' FieldReturnType '"
			FieldSprinklerLoc:="' FieldSprinklerLoc '"
			FieldSprinklerDist:=' FieldSprinklerDist '
			FieldRotateDirection:="' FieldRotateDirection '"
			FieldRotateTimes:=' FieldRotateTimes '
			FieldDriftCheck:=' FieldDriftCheck '
			nm_CameraRotation(Dir, count) {
				Static LR := 0, UD := 0, init := OnExit((*) => send("{" Rot%(LR > 0 ? "Left" : "Right")% " " Mod(Abs(LR), 8) "}{" Rot%(UD > 0 ? "Up" : "Down")% " " Abs(UD) "}"), -1)
				send "{" Rot%Dir% " " count "}"
				Switch Dir,0 {
					Case "Left": LR -= count
					Case "Right": LR += count
					Case "Up": UD -= count
					Case "Down": UD += count
				}
			}
			'
			)
		) ; create / replace cycled walk script for this gather session
	else
		Send "{F13}" ; start new cycle
	DetectHiddenWindows 0

	if (KeyWait("F14", "D T5 L") = 0) ; wait for pattern start
		nm_endWalk()
}

nm_loot(length, reps, direction, tokenlink:=0){ ; length in tiles instead of ms (old)
	global FwdKey, LeftKey, BackKey, RightKey, KeyDelay, bitmaps

	movement :=
	(
	'
	loop ' reps ' {
		' nm_Walk(length, FwdKey) '
		' nm_Walk(1.5, %direction%Key) '
		' nm_Walk(length, BackKey) '
		' nm_Walk(1.5, %direction%Key) '
	}
	'
	)

	nm_createWalk(movement)
	KeyWait "F14", "D T5 L"

	if (tokenlink = 0) ; wait for pattern finish
		KeyWait "F14", "T" length*reps " L"
	else ; wait for token link or pattern finish
	{
		GetRobloxClientPos()
		Sleep 1000 ; primary delay, only accept token links after this
		DllCall("GetSystemTimeAsFileTime","int64p",&s:=0)
		n := s, f := s+length*reps*10000000 ; timeout at length * reps
		while ((n < f) && GetKeyState("F14"))
		{
			pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth-400 "|" windowY+windowHeight-400 "|400|400")
			if (Gdip_ImageSearch(pBMScreen, bitmaps["tokenlink"], , , , , , 50, , 7) = 1)
			{
				Gdip_DisposeImage(pBMScreen)
				break
			}
			Gdip_DisposeImage(pBMScreen)
			Sleep 50
			DllCall("GetSystemTimeAsFileTime","int64p",&n)
		}
	}
	nm_endWalk()
}

nm_convert(){
	global AFBrollingDice, AFBuseGlitter, AFBuseBooster, CurrentField, HiveConfirmed, EnzymesKey, LastEnzymes
		, ConvertStartTime, TotalConvertTime, SessionConvertTime
		, BackpackPercent, BackpackPercentFiltered
		, PFieldBoosted, GatherFieldBoosted, GatherFieldBoostedStart, LastGlitter, GlitterKey
		, GameFrozenCounter, LastConvertBalloon, ConvertBalloon, ConvertMins, HiveBees, ConvertGatherFlag

	if (nm_NightInterrupt() || nm_MondoInterrupt()) {
		nm_setStatus("Waggle", "Convert skipped - " (nm_NightInterrupt() ? "night" : "Mondo Chick time")) ; [Waggle] say why
		return
	}

	hwnd := GetRobloxHWND()
	offsetY := GetYOffset(hwnd)
	GetRobloxClientPos(hwnd)
	pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY+36 "|400|120")
	; [Waggle] after a reset the Make Honey (E) button can take a moment to appear: look for it for up to 5 s
	; (it used to be checked once, so a full backpack was taken straight back to the field unconverted)
	if (HiveConfirmed && (state != "Converting")) {
		Loop 20 {
			if (Gdip_ImageSearch(pBMScreen, bitmaps["e_button"], , , , , , 2, , 6) != 0)
				break
			Gdip_DisposeImage(pBMScreen), Sleep(250)
			GetRobloxClientPos(hwnd)
			pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY+36 "|400|120")
		}
	}
	if ((HiveConfirmed = 0) || (state = "Converting") || (Gdip_ImageSearch(pBMScreen, bitmaps["e_button"], , , , , , 2, , 6) = 0)) {
		Gdip_DisposeImage(pBMScreen)
		; [Waggle] at the hive with pollen but still no button: reset once more so the backpack gets converted
		static wagRetry := 0
		if (HiveConfirmed && (state != "Converting") && (BackpackPercentFiltered > 10) && !wagRetry) {
			nm_setStatus("Failed", "Convert - no Make Honey button at the hive, resetting to try again")
			WaggleHiveShot("noconvert")
			wagRetry := 1
			try nm_Reset(0, 0, 1, 1)
			wagRetry := 0
		}
		return
	}
	if (Gdip_ImageSearch(pBMScreen, bitmaps["makehoney"], , , , , , 2, , 2) = 1) {
		SendInput "{" SC_E " down}"
		Sleep 100
		SendInput "{" SC_E " up}"
	}
	Gdip_DisposeImage(pBMScreen)
	ConvertStartTime:=nowUnix()
	inactiveHoney:=0
	ballooncomplete:=0
	;empty pack
	if (BackpackPercentFiltered > 0) {
		nm_setStatus("Converting", "Backpack")
		while (((BackpackConvertTime := nowUnix()-ConvertStartTime)<300) && (BackpackPercentFiltered>0)) { ;5 mins
			Sleep 1000
			nm_AutoFieldBoost(currentField)
			if(AFBuseGlitter || AFBuseBooster) {
				nm_setStatus("Interrupted", "AFB")
				return
			}
			if (disconnectcheck()) {
				return
			}
			if (PFieldBoosted && (nowUnix()-GatherFieldBoostedStart)>780 && (nowUnix()-GatherFieldBoostedStart)<900 && (nowUnix()-LastGlitter)>900 && GlitterKey!="none") {
				nm_setStatus("Interrupted", "Field Boosted")
				return
			}
			inactiveHoney := (nm_activeHoney() = 0) ? inactiveHoney + 1 : 0
			if (BackpackConvertTime>60 && inactiveHoney>30) {
				nm_setStatus("Interrupted", "Inactive Honey")
				GameFrozenCounter++
				return
			}
			GetRobloxClientPos(hwnd)
			pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY+36 "|" windowWidth//2+200 "|" windowHeight-offsetY-36)
			if (Gdip_ImageSearch(pBMScreen, bitmaps["makehoney"], , , , 400, 120, 2, , 2) = 1) {
				SendInput "{" SC_E " down}"
				Sleep 100
				SendInput "{" SC_E " up}"
			}
			if ((Gdip_ImageSearch(pBMScreen, bitmaps["e_button"], , , , 400, 120, 2, , 6) = 0)
				|| ((Gdip_ImageSearch(pBMScreen, bitmaps["hiveballoon"], , windowWidth//2, windowHeight-offsetY-36-400, , , 40, , 3) = 1) && (ballooncomplete:=1))) {
				Gdip_DisposeImage(pBMScreen)
				break
			}
			Gdip_DisposeImage(pBMScreen)
		}
		duration := DurationFromSeconds(BackpackConvertTime, "mm:ss")
		nm_setStatus("Converting", "Backpack Emptied`nTime: " duration)
	}
	else
		nm_setStatus("Waggle", "Convert: the bag reads empty (" BackpackPercentFiltered "%)") ; [Waggle] say why nothing was converted
	;empty balloon
	if((ConvertBalloon="always") || (ConvertBalloon="Every" && (nowUnix() - LastConvertBalloon)>(ConvertMins*60)) || (ConvertBalloon="Gather" && (ConvertGatherFlag=1 || (nowUnix() - LastConvertBalloon)>2700))) {
		ConvertGatherFlag := 0
		;balloon check
		strikes:=0
		while ((strikes <= 5) && (A_Index <= 50)) {
			GetRobloxClientPos(hwnd)
			pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY+36 "|" windowWidth//2+200 "|" windowHeight-offsetY-36)
			if ((ballooncomplete = 1) || (Gdip_ImageSearch(pBMScreen, bitmaps["hiveballoon"], , windowWidth//2, windowHeight-offsetY-36-400, , , 40, , 3) = 1)) {
				Gdip_DisposeImage(pBMScreen)
				nm_setStatus("Converting", "Balloon Refreshed")
				IniWrite LastConvertBalloon:=nowUnix(), "settings\wh_config.ini", "Settings", "LastConvertBalloon"
				PostSubmacroMessage("background", 0x5554, 6, LastConvertBalloon)
				strikes := 10
				break
			}
			if (Gdip_ImageSearch(pBMScreen, bitmaps["e_button"], , , , 400, 120, 2, , 6) != 1)
				strikes++
			Gdip_DisposeImage(pBMScreen)
			Sleep 100
		}
		if (strikes <= 5) {
			BalloonStartTime:=nowUnix()
			inactiveHoney:=0
			nm_setStatus("Converting", "Balloon")
			; [Waggle] 30 min (was 10): a big balloon took longer than 10 min on 2026-12-16 and was left half full.
			; The inactive-honey check below still ends this when nothing is being converted.
			while((BalloonConvertTime := nowUnix()-BalloonStartTime)<1800) {
				nm_AutoFieldBoost(currentField)
				if(AFBuseGlitter || AFBuseBooster) {
					nm_setStatus("Interrupted", "AFB")
					return
				}
				inactiveHoney := (nm_activeHoney() = 0) ? inactiveHoney + 1 : 0
				if(((EnzymesKey!="none") && (!PFieldBoosted || (PFieldBoosted && GatherFieldBoosted))) && (nowUnix()-LastEnzymes)>600 && (inactiveHoney = 0)) {
					Send "{" EnzymesKey "}"
					LastEnzymes:=nowUnix()
					IniWrite LastEnzymes, "settings\wh_config.ini", "Boost", "LastEnzymes"
				}
				if (BalloonConvertTime>60 && inactiveHoney>30) {
					nm_setStatus("Interrupted", "Inactive Honey")
					GameFrozenCounter++
					return
				}
				if (disconnectcheck()) {
					return
				}
				if ((PFieldBoosted = 1) && (nowUnix()-GatherFieldBoostedStart)>780 && (nowUnix()-GatherFieldBoostedStart)<900 && (nowUnix()-LastGlitter)>900 && GlitterKey!="none") {
					nm_setStatus("Interrupted", "Field Boosted")
					return
				}
				GetRobloxClientPos(hwnd)
				if (Mod(A_Index, 30) = 0) {
					MouseMove windowX+windowWidth-30, windowY+offsetY+16
					click
				}
				pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2-200 "|" windowY+offsetY+36 "|" windowWidth//2+200 "|" windowHeight-offsetY-36)
				if (Gdip_ImageSearch(pBMScreen, bitmaps["makehoney"], , , , 400, 120, 2, , 2) = 1) {
					SendInput "{" SC_E " down}"
					Sleep 100
					SendInput "{" SC_E " up}"
				}
				if ((Gdip_ImageSearch(pBMScreen, bitmaps["e_button"], , , , 400, 120, 2, , 6) = 0)
					|| (Gdip_ImageSearch(pBMScreen, bitmaps["hiveballoon"], , windowWidth//2, windowHeight-offsetY-36-400, , , 40, , 3) = 1)) {
					Gdip_DisposeImage(pBMScreen)
					ballooncomplete:=1
					break
				}
				Gdip_DisposeImage(pBMScreen)
				Sleep 1000
			}
			if(ballooncomplete){
				duration := DurationFromSeconds(BalloonConvertTime, "mm:ss")
				nm_setStatus("Converting", "Balloon Refreshed`nTime: " duration)
				IniWrite LastConvertBalloon:=nowUnix(), "settings\wh_config.ini", "Settings", "LastConvertBalloon"
				PostSubmacroMessage("background", 0x5554, 6, LastConvertBalloon)
			}
		}
	}
	TotalConvertTime:=TotalConvertTime+(nowUnix()-ConvertStartTime)
	SessionConvertTime:=SessionConvertTime+(nowUnix()-ConvertStartTime)
	ConvertStartTime:=0
}

nm_setSprinkler(field, loc, dist){
	global FwdKey, LeftKey, BackKey, RightKey, SC_1, SC_Space, KeyDelay, SprinklerType, MoveSpeedNum

	if (SprinklerType = "None")
		return

	;field dimensions
	switch field, 0
	{
		case "sunflower":
		flen:=1250*dist/10
		fwid:=2000*dist/10

		case "dandelion":
		flen:=2500*dist/10
		fwid:=1000*dist/10

		case "mushroom":
		flen:=1250*dist/10
		fwid:=1750*dist/10

		case "blue flower":
		flen:=2750*dist/10
		fwid:=750*dist/10

		case "clover":
		flen:=2000*dist/10
		fwid:=1500*dist/10

		case "spider":
		flen:=2000*dist/10
		fwid:=2000*dist/10

		case "strawberry":
		flen:=1500*dist/10
		fwid:=2000*dist/10

		case "bamboo":
		flen:=3000*dist/10
		fwid:=1250*dist/10

		case "pineapple":
		flen:=1750*dist/10
		fwid:=3000*dist/10

		case "stump":
		flen:=1500*dist/10
		fwid:=1500*dist/10

		case "cactus","pumpkin":
		flen:=1500*dist/10
		fwid:=2500*dist/10

		case "pine tree":
		flen:=2500*dist/10
		fwid:=1750*dist/10

		case "rose":
		flen:=2500*dist/10
		fwid:=1500*dist/10

		case "mountain top":
		flen:=2250*dist/10
		fwid:=1500*dist/10

		case "pepper","coconut":
		flen:=1500*dist/10
		fwid:=2250*dist/10
	}

	MoveSpeedFactor:=round(18/MoveSpeedNum, 2)

	;move to start position
	if(InStr(loc, "Upper")){
		nm_Move(flen*MoveSpeedFactor, FwdKey)
	} else if(InStr(loc, "Lower")){
		nm_Move(flen*MoveSpeedFactor, BackKey)
	}
	if(InStr(loc, "Left")){
		nm_Move(fwid*MoveSpeedFactor, LeftKey)
	} else if(InStr(loc, "Right")){
		nm_Move(fwid*MoveSpeedFactor, RightKey)
	}
	if(loc="center")
		Sleep 1000
	;set sprinkler(s)
	if(SprinklerType="Supreme" || SprinklerType="Basic") {
		Send "{" SC_1 "}"
		return
	} else {
		nm_JumpSprinkler(1)
	}
	if(SprinklerType="Silver" || SprinklerType="Golden" || SprinklerType="Diamond") {
		if(InStr(loc, "Upper")){
			nm_Move(1000*MoveSpeedFactor, BackKey)
		} else {
			nm_Move(1000*MoveSpeedFactor, FwdKey)
		}
		DllCall("Sleep","UInt",500)
		nm_JumpSprinkler()
	}
	if(SprinklerType="Silver") {
		if(InStr(loc, "Upper")){
			nm_Move(1000*MoveSpeedFactor, FwdKey)
		} else {
			nm_Move(1000*MoveSpeedFactor, BackKey)
		}
	}
	if(SprinklerType="Golden" || SprinklerType="Diamond") {
		if(InStr(loc, "Left")){
			nm_Move(1000*MoveSpeedFactor, RightKey)
		} else {
			nm_Move(1000*MoveSpeedFactor, LeftKey)
		}
		DllCall("Sleep","UInt",500)
		nm_JumpSprinkler()
	}
	if(SprinklerType="Golden") {
		if(InStr(loc, "Upper")){
			if(InStr(loc, "Left")){
				nm_Move(1400*MoveSpeedFactor, FwdKey, LeftKey)
			} else {
				nm_Move(1400*MoveSpeedFactor, FwdKey, RightKey)
			}
		} else {
			if(InStr(loc, "Left")){
				nm_Move(1400*MoveSpeedFactor, BackKey, LeftKey)
			} else {
				nm_Move(1400*MoveSpeedFactor, BackKey, RightKey)
			}
		}
	}
	if(SprinklerType="Diamond") {
		if(InStr(loc, "Upper")){
			nm_Move(1000*MoveSpeedFactor, FwdKey)
		} else {
			nm_Move(1000*MoveSpeedFactor, BackKey)
		}
		DllCall("Sleep","UInt",500)
		nm_JumpSprinkler()
		if(InStr(loc, "Left")){
			nm_Move(1000*MoveSpeedFactor, LeftKey)
		} else {
			nm_Move(1000*MoveSpeedFactor, RightKey)
		}
	}
}

nm_JumpSprinkler(resetDelay := 0){
	static JumpDelay := 200
	if resetDelay
		JumpDelay := 200

	GetRobloxClientPos()
	success := 0
	Loop 3 {
		Send "{" SC_Space " down}"
		Sleep JumpDelay
		Send "{" SC_1 "}{" SC_Space " up}"
		Sleep 500
		pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth-356 "|" windowY+windowHeight-326 "|340|300")
		if (Gdip_ImageSearch(pBMScreen, bitmaps["standing"], , , , , , 20) = 1) { ; jumped too high
			JumpDelay := Max(JumpDelay - 50, 100)
		} else if (Gdip_ImageSearch(pBMScreen, bitmaps["thisclose"], , , , , , 20) = 1) { ; not high enough
			JumpDelay := Min(JumpDelay + 50, 500)
		} else {
			success := 1
		}
		Gdip_DisposeImage(pBMScreen)
		Sleep 600 - JumpDelay
		if (success = 1)
			break
	}

	return success
}

nm_fieldDriftCompensation(){
	global FwdKey, LeftKey, BackKey, RightKey, DisableToolUse
	static wagSeen := 0, wagMissed := 0

	GetRobloxClientPos()
	winUp := Floor(windowHeight / 2.14), winDown := Floor(windowHeight / 1.88)
	winLeft := Floor(windowWidth / 2.14), winRight := Floor(windowWidth / 1.88)

	hmove := vmove := 0
	; [Waggle] count how often the sprinkler is seen; trees and walls hide a corner sprinkler from the camera.
	; Do NOT zoom out here to look for it: the camera is already fully out, so zooming back in ratchets it closer.
	found := nm_LocateSprinkler(&x, &y)
	(found = 1) ? wagSeen++ : wagMissed++
	if (Mod(wagSeen + wagMissed, 10) = 0)
		nm_setStatus("Waggle", "Field drift check: sprinkler seen " wagSeen ", not seen " wagMissed)
	if (found != 1)
		WaggleBackToFlowers()
	if ((found = 1) && !(x >= winLeft && x <= winRight && y >= winUp && y <= winDown)) {
		if (!DisableToolUse)
			click "down"
		if ((x < winleft) && (hmove := LeftKey))
			sendinput "{" LeftKey " down}"
		else if ((x > winRight) && (hmove := RightKey))
			sendinput "{" RightKey " down}"
		if ((y < winUp) && (vmove := FwdKey))
			sendinput "{" FwdKey " down}"
		else if ((y > winDown) && (vmove := BackKey))
			sendinput "{" BackKey " down}"
		while (hmove || vmove) {
			if (((hmove = LeftKey) && (x >= winLeft)) || ((hmove = RightKey) && (x <= winRight))) {
				sendinput "{" hmove " up}"
				hmove := ""
			}
			if (((vmove = FwdKey) && (y >= winUp)) || ((vmove = BackKey) && (y <= winDown))) {
				sendinput "{" vmove " up}"
				vmove := ""
			}
			Sleep 20
			if ((A_Index >= 300)) {
				sendinput "{" LeftKey " up}{" RightKey " up}{" FwdKey " up}{" BackKey " up}"
				break
			}
			if (nm_LocateSprinkler(&x, &y) = 0) {
				sendinput "{" LeftKey " up}{" RightKey " up}{" FwdKey " up}{" BackKey " up}"
				Loop 25 {
					Sleep 20
					if (nm_LocateSprinkler(&x, &y) = 1) {
						sendinput (hmove ? "{" hmove " down} " : "") (vmove ? "{" vmove " down} " : "")
						continue 2
					}
				}
				break
			}
		}
		click "up"
	}
}

; [Waggle] The sprinkler is hidden from the camera most of the time in corner fields (trees, walls), so drift
; is often not corrected and the character walks off the field. When the ground under the feet is plain grass
; with no flowers, walk toward the nearest flowers on screen (screen up = FwdKey, like the drift correction)
; until it stands on flowers again. Under trees there is neither grass nor flowers, so nothing happens there.
WaggleGroundUnderFeet(pBM, W, H, &flower, &grass) {
	flower := grass := t := 0
	x0 := Round(W*0.4375), x1 := Round(W*0.5625), y0 := Round(H*0.546), y1 := Round(H*0.667), st := Max(3, Round(H/180))
	Loop Floor((y1-y0)/st) {
		y := y0 + (A_Index-1)*st
		Loop Floor((x1-x0)/st) {
			c := Gdip_GetPixel(pBM, x0 + (A_Index-1)*st, y), r := (c>>16)&255, g := (c>>8)&255, b := c&255, t++
			flower += WaggleIsFlowerColour(r, g, b)
			grass += (r >= 60 && r <= 100 && g >= 128 && g <= 162 && b >= 25 && b <= 82 && g-r >= 45)
		}
	}
	flower := t ? 100*flower/t : 0, grass := t ? 100*grass/t : 0
}

WaggleBackToFlowers() {
	global FwdKey, LeftKey, BackKey, RightKey, windowX, windowY, windowWidth, windowHeight
	GetRobloxClientPos()
	W := windowWidth, H := windowHeight
	if (W < 200 || H < 200)
		return 0
	pBM := Gdip_BitmapFromScreen(windowX "|" windowY "|" W "|" H)
	WaggleGroundUnderFeet(pBM, W, H, &fl, &gr)
	if !(gr >= 50 && fl < 5) {
		Gdip_DisposeImage(pBM)
		return 0
	}
	; nearest flowers: 8 screen directions from the feet, first patch that is at least 20% flowers
	cx := W//2, cy := Round(H*0.6), k := H/1080, best := 0, bestD := 99999
	for d in [[0,-1],[0,1],[-1,0],[1,0],[-0.707,-0.707],[0.707,-0.707],[-0.707,0.707],[0.707,0.707]] {
		Loop 12 {
			dist := (40 + A_Index*40)*k, px := Round(cx + d[1]*dist), py := Round(cy + d[2]*dist)
			if (px < 20 || py < 120*k || px > W-20 || py > H-160*k)
				break
			n := t := 0
			Loop 7 {
				yy := py + (A_Index-4)*4
				Loop 7
					c := Gdip_GetPixel(pBM, px + (A_Index-4)*4, yy), t++, n += WaggleIsFlowerColour((c>>16)&255, (c>>8)&255, c&255)
			}
			if (100*n/t >= 20) {
				if (dist < bestD)
					bestD := dist, best := d
				break
			}
		}
	}
	Gdip_DisposeImage(pBM)
	if !best {
		nm_setStatus("Waggle", "Off the field: no flowers in sight to walk back to")
		return 0
	}
	keys := []
	(best[1] < -0.3) ? keys.Push(LeftKey) : (best[1] > 0.3) ? keys.Push(RightKey) : 0
	(best[2] < -0.3) ? keys.Push(FwdKey) : (best[2] > 0.3) ? keys.Push(BackKey) : 0
	down := up := ""
	for key in keys
		down .= "{" key " down}", up .= "{" key " up}"
	SendInput down
	start := A_TickCount, back := 0
	while (A_TickCount - start < 4000) {
		Sleep 150
		pBM := Gdip_BitmapFromScreen(windowX "|" windowY "|" W "|" H)
		WaggleGroundUnderFeet(pBM, W, H, &fl, &gr)
		Gdip_DisposeImage(pBM)
		if (fl >= 8 || gr < 30) {
			back := 1
			Sleep 350 ; a step further in, away from the edge
			break
		}
	}
	SendInput up
	nm_setStatus("Waggle", (back ? "Off the field: walked back onto the flowers" : "Off the field: walked toward the flowers but did not reach them") " (" Round((A_TickCount - start)/1000, 1) " s)")
	return back
}

nm_LocateSprinkler(&X:="", &Y:=""){ ; find client coordinates of approximately closest saturator to player/center
	global bitmaps, sprinklerImages
	n := sprinklerImages.Length

	hwnd := GetRobloxHWND()
	offsetY := GetYOffset(hwnd)
	GetRobloxClientPos(hwnd)
	pBMScreen := Gdip_BitmapFromScreen(windowX "|" (windowY + offsetY + 75) "|" (hWidth := windowWidth) "|" (hHeight := windowHeight - offsetY - 75) "|")

	Gdip_LockBits(pBMScreen, 0, 0, hWidth, hHeight, &hStride, &hScan, &hBitmapData, 1)
	hWidth := NumGet(hBitmapData, 0, "UInt"), hHeight := NumGet(hBitmapData, 4, "UInt")

	local n1width, n1height, n1Stride, n1Scan, n1BitmapData
		, n1width, n1height, n2Stride, n2Scan, n2BitmapData
		, n1width, n1height, n3Stride, n3Scan, n3BitmapData
	for i,k in sprinklerImages
	{
		Gdip_GetImageDimensions(bitmaps[k], &n%i%Width, &n%i%Height)
		Gdip_LockBits(bitmaps[k], 0, 0, n%i%Width, n%i%Height, &n%i%Stride, &n%i%Scan, &n%i%BitmapData)
		n%i%Width := NumGet(n%i%BitmapData, 0, "UInt"), n%i%Height := NumGet(n%i%BitmapData, 4, "UInt")
	}

	d := 11 ; divisions (odd positive integer such that w,h > n%i%Width,n%i%Height for all i<=n)
	m := d//2 ; midpoint of d (along with m + 1), used frequently in calculations
	v := 50 ; variation
	w := hWidth//d, h := hHeight//d

	; to search from centre (approximately), we will split the rectangle like a pinwheel configuration and search outwards (notice SearchDirection)
	Loop m + 1
	{
		if (A_Index = 1)
		{
			; initial rectangle (center)
			d1 := m, d2 := m + 1
			OuterX1 := d1 * w, OuterX2 := d2 * w
			OuterY1 := d1 * h, OuterY2 := d2 * h
			Loop n
				if (Gdip_MultiLockedBitsSearch(hStride, hScan, hWidth, hHeight, n%A_Index%Stride, n%A_Index%Scan, n%A_Index%Width, n%A_Index%Height, &pos, OuterX1, OuterY1, OuterX2-n%A_Index%Width+1, OuterY2-n%A_Index%Height+1, v, 1, 1) > 0)
					break 2
		}
		else
		{
			; upper-right
			dx1 := m + 2 - A_Index, dx2 := m + A_Index
			OuterX1 := dx1 * w, OuterX2 := dx2 * w
			dy1 := m + 1 - A_Index, dy2 := m + 2 - A_Index
			OuterY1 := dy1 * h, OuterY2 := dy2 * h
			Loop n
				if (Gdip_MultiLockedBitsSearch(hStride, hScan, hWidth, hHeight, n%A_Index%Stride, n%A_Index%Scan, n%A_Index%Width, n%A_Index%Height, &pos, OuterX1, OuterY1, OuterX2-n%A_Index%Width+1, OuterY2-n%A_Index%Height+1, v, 2, 1) > 0)
					break 2

			; lower-right
			dx1 := m - 1 + A_Index, dx2 := m + A_Index
			OuterX1 := dx1 * w, OuterX2 := dx2 * w
			dy1 := m + 2 - A_Index, dy2 := m + A_Index
			OuterY1 := dy1 * h, OuterY2 := dy2 * h
			Loop n
				if (Gdip_MultiLockedBitsSearch(hStride, hScan, hWidth, hHeight, n%A_Index%Stride, n%A_Index%Scan, n%A_Index%Width, n%A_Index%Height, &pos, OuterX1, OuterY1, OuterX2-n%A_Index%Width+1, OuterY2-n%A_Index%Height+1, v, 5, 1) > 0)
					break 2

			; lower-left
			dx1 := m + 1 - A_Index, dx2 := m - 1 + A_Index
			OuterX1 := dx1 * w, OuterX2 := dx2 * w
			dy1 := m - 1 + A_Index, dy2 := m + A_Index
			OuterY1 := dy1 * h, OuterY2 := dy2 * h
			Loop n
				if (Gdip_MultiLockedBitsSearch(hStride, hScan, hWidth, hHeight, n%A_Index%Stride, n%A_Index%Scan, n%A_Index%Width, n%A_Index%Height, &pos, OuterX1, OuterY1, OuterX2-n%A_Index%Width+1, OuterY2-n%A_Index%Height+1, v, 4, 1) > 0)
					break 2

			; upper-left
			dx1 := m + 1 - A_Index, dx2 := m + 2 - A_Index
			OuterX1 := dx1 * w, OuterX2 := dx2 * w
			dy1 := m + 1 - A_Index, dy2 := m - 1 + A_Index
			OuterY1 := dy1 * h, OuterY2 := dy2 * h
			Loop n
				if (Gdip_MultiLockedBitsSearch(hStride, hScan, hWidth, hHeight, n%A_Index%Stride, n%A_Index%Scan, n%A_Index%Width, n%A_Index%Height, &pos, OuterX1, OuterY1, OuterX2-n%A_Index%Width+1, OuterY2-n%A_Index%Height+1, v, 7, 1) > 0)
					break 2
		}
	}

	Gdip_UnlockBits(pBMScreen,&hBitmapData)
	for i,k in sprinklerImages
		Gdip_UnlockBits(bitmaps[k],&n%i%BitmapData)
	Gdip_DisposeImage(pBMScreen)

	if pos
	{
		x := SubStr(pos, 1, InStr(pos, ",") - 1), y := 75 + SubStr(pos, InStr(pos, ",") + 1)
		return 1
	}
	else
	{
		x := "", y := ""
		return 0
	}
}

nm_activeHoney(){
	global HiveBees, GameFrozenCounter
	if (hwnd := GetRobloxHWND()) {
		GetRobloxClientPos(hwnd)
		offsetY := GetYOffset(hwnd)
		x1 := windowX + windowWidth//2 - 90
		y1 := windowY + offsetY
		try
			result := PixelSearch(&bx2, &by2, x1, y1, x1+70, y1+34, 0xFFE280, 20)
		catch
			result := 0
		if (result = 1){
			GameFrozenCounter:=0
			return 1
		} else {
			if(HiveBees<25){
				x1 := windowX + windowWidth//2 + 210
				y1 := windowY + offsetY
				try
					result := PixelSearch(&bx2, &by2, x1, y1, x1+70, y1+34, 0xFFFFFF, 20)
				catch
					result := 0
				return result
			} else {
				return 0
			}
		}
	} else {
		return 0
	}
}
