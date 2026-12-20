/***********************************************************
* @description: Functions for automating the Roblox window
* @author SP
***********************************************************/

; Updates global variables windowX, windowY, windowWidth, windowHeight
; Optionally takes a known window handle to skip GetRobloxHWND call
; Returns: 1 = successful; 0 = TargetError
GetRobloxClientPos(hwnd?)
{
    global windowX, windowY, windowWidth, windowHeight
    if !IsSet(hwnd)
        hwnd := GetRobloxHWND()

    try
        WinGetClientPos &windowX, &windowY, &windowWidth, &windowHeight, "ahk_id " hwnd
    catch TargetError
        return windowX := windowY := windowWidth := windowHeight := 0
    else
        return 1
}

; Returns: hWnd = successful; 0 = window not found
GetRobloxHWND()
{
	if (hwnd := WinExist("Roblox ahk_exe RobloxPlayerBeta.exe"))
		return hwnd
	else if (WinExist("Roblox ahk_exe ApplicationFrameHost.exe"))
    {
        try
            hwnd := ControlGetHwnd("ApplicationFrameInputSinkWindow1")
        catch TargetError
		    hwnd := 0
        return hwnd
    }
	else
		return 0
}

; Finds the y-offset of GUI elements in the current Roblox window
; Image is specific to BSS but can be altered for use in other games
; Optionally takes a known window handle to skip GetRobloxHWND call
; Returns: offset (integer), defaults to 0 on fail (ByRef param fail is then set to 1, else 0)
GetYOffset(hwnd?, &fail?)
{
	static hRoblox := 0, offset := 0
    if !IsSet(hwnd)
        hwnd := GetRobloxHWND()

	if (hwnd = hRoblox)
	{
		fail := 0
		return offset
	}
	else if WinExist("ahk_id " hwnd)
	{
		try WinActivate "Roblox"
		GetRobloxClientPos(hwnd)
		pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2 "|" windowY "|60|100")

		Loop 20 ; for red vignette effect
		{ 
			if ((Gdip_ImageSearch(pBMScreen, bitmaps["toppollen"], &pos, , , , , 20) = 1)
				&& (Gdip_ImageSearch(pBMScreen, bitmaps["toppollenfill"], , x := SubStr(pos, 1, (comma := InStr(pos, ",")) - 1), y := SubStr(pos, comma + 1), x + 41, y + 10, 20) = 0))
			{
				Gdip_DisposeImage(pBMScreen)
				hRoblox := hwnd, fail := 0
				return offset := y - 14
			}
			else
			{
				if (A_Index = 20)
				{
					; [Waggle] the "Pollen" text template no longer matches every game version (text drawn 1px larger),
					; so find the cream label box by shape instead and derive the same offset from it
					top := WaggleFindPollenBoxTop(pBMScreen)
					Gdip_DisposeImage(pBMScreen)
					; [Waggle] Roblox may not be in front yet (or something covers it): read the Roblox window itself
					if (top < 0 && (pWin := WaggleCaptureClientTop(hwnd, windowWidth)))
						top := WaggleFindPollenBoxTop(pWin), Gdip_DisposeImage(pWin)
					if (top >= 0)
					{
						hRoblox := hwnd, fail := 0
						return offset := top + 1
					}
					fail := 1
					return 0 ; default offset, change this if needed
				}
				else
				{
					Sleep 50
					Gdip_DisposeImage(pBMScreen)
					pBMScreen := Gdip_BitmapFromScreen(windowX+windowWidth//2 "|" windowY "|60|100")
				}				
			}
		}
	}
	else
		return 0
}

; [Waggle] Finds the top row of the cream "Pollen" label box in a capture taken from the top centre of the
; Roblox window (same area GetYOffset uses). Checks the box shape: solid cream rows, dark label text
; 12-26 rows below the top, and solid cream again about 30 rows below. Returns the row, or -1.
WaggleFindPollenBoxTop(pBM)
{
	w := Gdip_GetImageWidth(pBM), h := Gdip_GetImageHeight(pBM)
	rows := []
	Loop h
	{
		y := A_Index - 1, cream := 0, dark := 0
		Loop w
		{
			c := Gdip_GetPixel(pBM, A_Index - 1, y), r := (c >> 16) & 0xff, g := (c >> 8) & 0xff, b := c & 0xff
			; [Waggle] the box is light grey-white (~217,218,219) and slightly see-through, so it takes a tint from
			; whatever is behind it: bluish over the blue hives (~221,225,243), cyan over a cyan name plate
			; (~220,242,242). Count any light pixel that stays close to grey, whatever the tint.
			; [Waggle] 2026-12-19: in front of a yellow hive it turns cream (~247,233,204, a spread of 43), so a spread
			; of 55 is allowed; the box shape, the label text and the row below are still all checked.
			mn := Min(r, g, b)
			if (mn > 175 && Max(r, g, b) - mn <= 55)
				cream++
			else if (r + g + b < 150)
				dark++
		}
		rows.Push({cream: cream, dark: dark})
	}
	full := w * 0.8
	Loop h - 32
	{
		y := A_Index ; 1-based index into rows
		if (rows[y].cream < full || (y > 1 && rows[y-1].cream >= full))
			continue
		ok := 1
		Loop 10 ; solid box for the first rows
			if (rows[y + A_Index].cream < full)
				ok := 0
		if !ok
			continue
		text := 0
		Loop 15 ; label text inside the box
			text += (rows[y + 11 + A_Index].dark >= 4)
		if (text >= 5 && rows[y + 30].cream >= full)
			return y - 1
	}
	return -1
}

; [Waggle] Recognises the blue "To Make Honey, Collect Pollen From Flower Fields" banner shown at your hive,
; by colour instead of by letter shapes. pBM = the same 350x60 area atHive() captures. Returns 1 or 0.
WaggleHiveBanner(pBM)
{
	w := Gdip_GetImageWidth(pBM), h := Gdip_GetImageHeight(pBM)
	blue := white := 0, total := w * h
	y := 0
	while (y < h)
	{
		x := 0
		while (x < w)
		{
			c := Gdip_GetPixel(pBM, x, y), r := (c >> 16) & 0xff, g := (c >> 8) & 0xff, b := c & 0xff
			if (b > 195 && r < 0x75 && g < 0xB5 && g >= r + 20 && b >= g + 25)
				blue++
			else if (r > 235 && g > 235 && b > 235)
				white++
			x += 2
		}
		y += 2
	}
	total := Ceil(w / 2) * Ceil(h / 2)
	return (blue >= total * 0.35 && white >= total * 0.04 && white <= total * 0.35)
}

; Returns: 1 = successful; 0 = TargetError
ActivateRoblox()
{
	try
		WinActivate "Roblox"
	catch
		return 0
	else
		return 1
}

; [Waggle] The whole client area of the Roblox window, taken with PrintWindow so it works even when another
; window covers Roblox. Returns a GDI+ bitmap (dispose it) or 0.
WaggleCaptureClient(hwnd)
{
	rect := Buffer(16, 0)
	if !DllCall("GetClientRect", "UPtr", hwnd, "Ptr", rect)
		return 0
	w := NumGet(rect, 8, "Int"), h := NumGet(rect, 12, "Int")
	if (w < 100 || h < 100)
		return 0
	hbm := CreateDIBSection(w, h), hdc := CreateCompatibleDC(), obm := SelectObject(hdc, hbm)
	ok := DllCall("PrintWindow", "UPtr", hwnd, "UPtr", hdc, "UInt", 3)
	p := ok ? Gdip_CreateBitmapFromHBITMAP(hbm) : 0
	SelectObject(hdc, obm), DeleteObject(hbm), DeleteDC(hdc)
	return p
}

; [Waggle] The same 60x100 area GetYOffset reads (top centre of the client area), taken from the Roblox window
; with PrintWindow (client area, full DirectX content), so it works even when another window covers Roblox.
; Returns a GDI+ bitmap (dispose it) or 0.
WaggleCaptureClientTop(hwnd, w)
{
	if (w < 120)
		return 0
	hbm := CreateDIBSection(w, 100), hdc := CreateCompatibleDC(), obm := SelectObject(hdc, hbm)
	ok := DllCall("PrintWindow", "UPtr", hwnd, "UPtr", hdc, "UInt", 3)
	pFull := Gdip_CreateBitmapFromHBITMAP(hbm)
	SelectObject(hdc, obm), DeleteObject(hbm), DeleteDC(hdc)
	if !ok {
		Gdip_DisposeImage(pFull)
		return 0
	}
	p := Gdip_CloneBitmapArea(pFull, w//2, 0, 60, 100)
	Gdip_DisposeImage(pFull)
	return p
}
