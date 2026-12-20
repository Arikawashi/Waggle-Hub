wh_InventorySearch(item, direction:="down", prescroll:=0, prescrolldir:="", scrolltoend:=1, max:=70){ ;~ item: string of item; direction: down or up; prescroll: number of scrolls before direction switch; prescrolldir: direction to prescroll, set blank for same as direction; scrolltoend: set 0 to omit scrolling to top/bottom after prescrolls; max: number of scrolls in total
	global bitmaps
	static hRoblox:=0, l:=0

	wh_OpenMenu("itemmenu")

	; detect inventory end for current hwnd
	if (hwnd := GetRobloxHWND())
	{
		if (hwnd != hRoblox)
		{
			ActivateRoblox()
			offsetY := GetYOffset(hwnd)
			GetRobloxClientPos(hwnd)
			pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+offsetY+150 "|306|" windowHeight-offsetY-150)

			Loop 40
			{
				if (Gdip_ImageSearch(pBMScreen, bitmaps["item"], &lpos, , , 6, , 2, , 2) = 1)
				{
					Gdip_DisposeImage(pBMScreen)
					l := SubStr(lpos, InStr(lpos, ",")+1)-60 ; image 20px, item 80px => y+20-80 = y-60
					hRoblox := hwnd
					break
				}
				else
				{
					if (A_Index = 40)
					{
						Gdip_DisposeImage(pBMScreen)
						return 0
					}
					else
					{
						Sleep 50
						Gdip_DisposeImage(pBMScreen)
						pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+offsetY+150 "|306|" windowHeight-offsetY-150)
					}
				}
			}
		}
	}
	else
		return 0 ; no roblox
	offsetY := GetYOffset(hwnd)

	WagInventorySeen("start") ; [Waggle] a fresh list of the item names read during this search

	; search inventory
	Loop max
	{
		ActivateRoblox()
		GetRobloxClientPos(hwnd)
		pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+offsetY+150 "|306|" l)

		; wait for red vignette effect to disappear
		Loop 40
		{
			if (Gdip_ImageSearch(pBMScreen, bitmaps["item"], , , , 6, , 2) = 1)
				break
			else
			{
				if (A_Index = 40)
				{
					Gdip_DisposeImage(pBMScreen)
					return 0
				}
				else
				{
					Sleep 50
					Gdip_DisposeImage(pBMScreen)
					pBMScreen := Gdip_BitmapFromScreen(windowX "|" windowY+offsetY+150 "|306|" l)
				}
			}
		}

		if ((bitmaps.Has(item) && Gdip_ImageSearch(pBMScreen, bitmaps[item], &pos, , , , , 10, , 5) = 1)
			|| (pos := WaggleInventoryFindByName(pBMScreen, item))) {
			Gdip_DisposeImage(pBMScreen)
			break ; item found
		}
		Gdip_DisposeImage(pBMScreen)

		switch A_Index
		{
			case (prescroll+1): ; scroll entire inventory on (prescroll+1)th search
			if (scrolltoend = 1)
			{
				Loop 100
				{
					SendEvent "{Click " windowX+30 " " windowY+offsetY+200 " 0}"
					SendInput "{Wheel" ((direction = "down") ? "Up" : "Down") "}"
					Sleep 50
				}
			}
			default: ; scroll once
			SendEvent "{Click " windowX+30 " " windowY+offsetY+200 " 0}"
			SendInput "{Wheel" ((A_Index <= prescroll) ? (prescrolldir ? ((prescrolldir = "Down") ? "Down" : "Up") : ((direction = "down") ? "Down" : "Up")) : ((direction = "down") ? "Down" : "Up")) "}"
			Sleep 50
		}
		Sleep 500 ; wait for scroll to finish
	}
	if (!pos && scrolltoend && (max >= 70))
		WagInventorySeen("full") ; [Waggle] scrolled the whole inventory without finding it: keep the names read as the full list
	return (pos ? [30, SubStr(pos, InStr(pos, ",")+1)+190] : 0) ; return list of coordinates for dragging
}

; [Waggle] fallback when an item's name picture doesn't match this game: read the item names in the inventory panel
; and find the line that is exactly the item's name ("BlueClayPlanter" = "Blue Clay Planter", letters only so
; "Heat-Treated Planter" matches too). Returns "x,y" like Gdip_ImageSearch (y = name top - 7), or "" when not seen.
WaggleInventoryFindByName(pBM, item) {
	want := StrLower(RegExReplace(item, "[^A-Za-z]"))
	try t := WagOcrBitmap(pBM, 2, &tops)
	catch
		return ""
	for i, line in StrSplit(RTrim(t, "`n"), "`n") {
		name := StrLower(RegExReplace(line, "[^A-Za-z]"))
		WagInventorySeen("add", name) ; [Waggle] remember every name read, for WagInventoryLacks
		if ((name = want) && (i <= tops.Length) && (tops[i] >= 0))
			return "0," Max(0, tops[i] - 7)
	}
	return ""
}

; [Waggle] The item names read while searching the inventory. When a search scrolls the whole inventory without
; finding its item, the names it read become the "full list" (with the time). A planter that is not on a full list
; from the last 15 minutes is not in the inventory, so it can be skipped without another reset, walk and full
; scroll (about 70 s each). The list only counts when the text reader read at least 20 lines, so a failed reader
; never makes the macro skip a planter it owns.
;   WagInventorySeen("start") / ("add", name) / ("full")    used by the search above
;   WagInventorySeen("list") -> Map of names, or 0 when there is no full list from the last 15 minutes
WagInventorySeen(what, name := "") {
	static current := Map(), full := Map(), fullAt := 0
	if (what = "start")
		current := Map()
	else if (what = "add") {
		if (name != "")
			current[name] := 1
	}
	else if (what = "full")
		full := current, fullAt := nowUnix(), current := Map()
	else if (what = "list")
		return (fullAt && (nowUnix() - fullAt < 900) && (full.Count >= 20)) ? full : 0
	return 0
}

; [Waggle] 1 when a full inventory scan of the last 15 minutes did not see this item ("PlasticPlanter" = "Plastic Planter")
WagInventoryLacks(item) {
	if !(seen := WagInventorySeen("list"))
		return 0
	return !seen.Has(StrLower(RegExReplace(item, "[^A-Za-z]")))
}

; [Waggle] the planters a full inventory scan read, for the log ("Tacky, Pesticide, Ticket"), or "" when there is no full list
WagInventoryPlantersSeen() {
	if !(seen := WagInventorySeen("list"))
		return ""
	out := ""
	for name in seen
		if ((StrLen(name) > 7) && (SubStr(name, -7) = "planter"))
			out .= (out ? ", " : "") StrTitle(SubStr(name, 1, -7))
	return out ? out : "none"
}

; [Waggle] an item in the inventory column (x 0-306) of pBM, by its name picture or else by its name text; sets pos "x,y"
WaggleFindInventoryItem(pBM, item, &pos) {
	global bitmaps
	pos := ""
	if (bitmaps.Has(item) && (Gdip_ImageSearch(pBM, bitmaps[item], &pos, , , 306, , 10, , 5) = 1))
		return 1
	pCol := Gdip_CloneBitmapArea(pBM, 0, 0, Min(306, Gdip_GetImageWidth(pBM)), Gdip_GetImageHeight(pBM))
	pos := WaggleInventoryFindByName(pCol, item)
	Gdip_DisposeImage(pCol)
	return (pos != "")
}
