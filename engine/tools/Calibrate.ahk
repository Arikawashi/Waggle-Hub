; Waggle Hub - self-calibrating pictures (reads the screen only: sends no keys or clicks, does not bring Roblox forward)
; Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
; Stand at your own hive, then run this. For each key picture the engine needs to find its way:
;   1. look in the screen area where the engine searches it;
;   2. if the stored picture no longer matches exactly, find the spot that fits it best;
;   3. make a new picture with the SAME shape (see-through pixels stay see-through) but the colours from your game;
;   4. keep it only if it fits well and matches exactly where it was taken.
; Kept pictures go to assets\images\calibrated\<name>.png; the engine loads them after its own pictures.
; Report: settings\picturecheck\calibrate.txt. Use -reset as the first argument to delete all calibrated pictures.
#SingleInstance Force
#NoTrayIcon
SetWorkingDir A_ScriptDir "\.."
#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "vision\Gdip_ImageSearch.ahk"
#Include "roblox\Roblox.ahk"

calDir := A_WorkingDir "\assets\images\calibrated"
out := A_WorkingDir "\settings\picturecheck"
DirCreate calDir
DirCreate out
OnError(LogErr)
LogErr(e, *) {
	FileAppend "ERROR line " e.Line ": " e.Message " | " e.Extra "`n", A_ScriptDir "\..\settings\picturecheck\calibrate.txt"
	ExitApp 2
}
try FileDelete out "\calibrate.txt"
if (A_Args.Length && A_Args[1] = "-reset") {
	n := 0
	Loop Files calDir "\*.png"
		FileDelete(A_LoopFileFullPath), n++
	FileAppend "Removed " n " calibrated pictures. The engine uses its own pictures again after a restart.`n", out "\calibrate.txt"
	ExitApp 0
}

pToken := Gdip_Startup()
bitmaps := Map(), bitmaps.CaseSense := 0
global Shrine := Map()
#Include "%A_ScriptDir%\..\assets\images"
#Include "offset\bitmaps.ahk"
#Include "general\bitmaps.ahk"
#Include "convert\bitmaps.ahk"
#Include "waggle_calibrated.ahk"   ; pictures calibrated before count as the current ones

hwnd := GetRobloxHWND()
if !hwnd {
	FileAppend "Roblox is not open.`n", out "\calibrate.txt"
	ExitApp 1
}
GetRobloxClientPos(hwnd)
w := windowWidth, h := windowHeight
hbm := CreateDIBSection(w, h), hdc := CreateCompatibleDC(), obm := SelectObject(hdc, hbm)
ok := DllCall("PrintWindow", "UPtr", hwnd, "UPtr", hdc, "UInt", 3)
pScreen := Gdip_CreateBitmapFromHBITMAP(hbm)
SelectObject(hdc, obm), DeleteObject(hbm), DeleteDC(hdc)
if !ok {
	FileAppend "Could not take a picture of the Roblox window.`n", out "\calibrate.txt"
	ExitApp 1
}
Gdip_SaveBitmapToFile(pScreen, out "\calibrate_screen.png")

; screen offset from the Pollen box shape (does not depend on the pictures being calibrated)
off := 0, offOk := 0
if (pTop := Gdip_CloneBitmapArea(pScreen, w//2, 0, 60, 100)) {
	top := WaggleFindPollenBoxTop(pTop), Gdip_DisposeImage(pTop)
	if (top >= 0)
		off := top + 1, offOk := 1
}
rep := "Waggle Hub picture calibration  " FormatTime(, "yyyy-MM-dd HH:mm:ss") "`n"
rep .= "Roblox client " w " x " h ", screen offset " (offOk ? off : "NOT FOUND (is the Honey/Pollen bar visible?)") "`n`n"
if !offOk {
	FileAppend rep "Nothing calibrated: the screen could not be read.`n", out "\calibrate.txt"
	ExitApp 1
}

; name, search area (x, y, w, h in the window, as the engine searches it), what must be on screen, and the independent
targets := [
	{name: "toppollen",     x: w//2,       y: 0,       w: 60,  h: 100, need: "the Honey/Pollen bar", check: "offset"},
	{name: "makehoney",     x: w//2 - 200, y: off,     w: 400, h: 125, need: "the Make Honey prompt (stand at your hive with pollen)", check: "prompt"},
	{name: "collectpollen", x: w//2 - 200, y: off,     w: 400, h: 125, need: "the Collect Pollen prompt (stand at your hive with an empty bag)", check: "prompt"},
	{name: "e_button",      x: w//2 - 200, y: off,     w: 400, h: 125, need: "the E key prompt at your hive", check: ""}
]
kept := 0
for t in targets {
	name := t.name
	if !bitmaps.Has(name) {
		rep .= Format("{:-14} not loaded`n", name)
		continue
	}
	pArea := Gdip_CloneBitmapArea(pScreen, t.x, t.y, t.w, t.h)
	if (Gdip_ImageSearch(pArea, bitmaps[name], , , , , , 2) = 1) {
		rep .= Format("{:-14} matches exactly already: nothing to do`n", name)
		Gdip_DisposeImage(pArea)
		continue
	}
	fit := BestFit(pArea, bitmaps[name])
	if (fit.mean > 40 || fit.count < 8) {
		rep .= Format("{:-14} not calibrated: no good fit (average difference {:.0f}). Is {} on screen?`n", name, fit.mean, t.need)
		Gdip_DisposeImage(pArea)
		continue
	}
	; the Pollen label sits 14 px below the box top the shape finder found (GetYOffset: offset = y - 14)
	if (t.check = "offset" && Abs(fit.y - 14 - off) > 1) {
		rep .= Format("{:-14} not calibrated: best fit at y={} gives offset {}, but the box shape says {}`n", name, fit.y, fit.y - 14, off)
		Gdip_DisposeImage(pArea)
		continue
	}
	; prompt text: the E key must be on screen, the fit must sit right beside it, and the other prompt must not be showing
	if (t.check = "prompt") {
		other := (name = "makehoney") ? "collectpollen" : "makehoney"
		why := ""
		if (Gdip_ImageSearch(pArea, bitmaps["e_button"], &epos, , , , , 2) != 1)
			why := "the E key prompt is not on screen, so the text can't be checked"
		else if (bitmaps.Has(other) && Gdip_ImageSearch(pArea, bitmaps[other], , , , , , 2) = 1)
			why := "the " other " prompt is showing instead, so " t.need " is not on screen now"
		else {
			ep := StrSplit(epos, ","), cy := fit.y + Gdip_GetImageHeight(bitmaps[name]) // 2
			if !(fit.x >= ep[1] + 40 && fit.x <= ep[1] + 260 && cy >= ep[2] + 10 && cy <= ep[2] + 60)
				why := Format("the best fit ({},{}) is not beside the E key ({},{})", fit.x, fit.y, ep[1], ep[2])
		}
		if why {
			rep .= Format("{:-14} not calibrated: {}`n", name, why)
			Gdip_DisposeImage(pArea)
			continue
		}
	}
	if (t.check = "") {
		rep .= Format("{:-14} does not match exactly (closest fit differs by {:.0f}); not replaced automatically (no independent check)`n", name, fit.mean)
		Gdip_DisposeImage(pArea)
		continue
	}
	pNew := Recolour(pArea, bitmaps[name], fit.x, fit.y)
	exact := (Gdip_ImageSearch(pArea, pNew, &pos, , , , , 2) = 1)
	if exact {
		Gdip_SaveBitmapToFile(pNew, calDir "\" name ".png")
		kept++
		rep .= Format("{:-14} CALIBRATED: best fit at {},{} in its area, {} (average difference was {:.0f}); the new picture matches exactly`n", name, fit.x, fit.y, (t.check = "offset") ? "offset check " (fit.y - 14) " = " off " OK" : "beside the E key, other prompt not showing", fit.mean)
	} else
		rep .= Format("{:-14} not calibrated: the new picture did not match exactly (fit {:.0f})`n", name, fit.mean)
	Gdip_DisposeImage(pNew), Gdip_DisposeImage(pArea)
}
rep .= "`n" kept " picture(s) calibrated." (kept ? " Restart the engine (Tools > Restart engine) to use them." : "") "`n"
FileAppend rep, out "\calibrate.txt"
Gdip_DisposeImage(pScreen)
Gdip_Shutdown(pToken)
ExitApp 0

; ---- helpers ----
; pixels as a flat array of ARGB values
Pixels(pBM, &bw, &bh) {
	bw := Gdip_GetImageWidth(pBM), bh := Gdip_GetImageHeight(pBM)
	Gdip_LockBits(pBM, 0, 0, bw, bh, &stride, &scan, &bd)
	a := []
	a.Capacity := bw * bh
	Loop bh {
		row := scan + (A_Index - 1) * stride
		Loop bw
			a.Push(NumGet(row, (A_Index - 1) * 4, "UInt"))
	}
	Gdip_UnlockBits(pBM, &bd)
	return a
}
; the spot in the area where the picture's visible pixels differ least (average of the largest channel difference)
BestFit(pArea, pTpl) {
	ap := Pixels(pArea, &aw, &ah), tp := Pixels(pTpl, &tw, &th)
	mask := []
	Loop th {
		j := A_Index - 1
		Loop tw
			if ((tp[j * tw + A_Index] >> 24) >= 128)
				mask.Push([A_Index - 1, j, tp[j * tw + A_Index]])
	}
	best := {x: 0, y: 0, mean: 999, count: mask.Length}
	if (mask.Length = 0 || tw > aw || th > ah)
		return best
	bestSum := 1e12
	Loop ah - th + 1 {
		y := A_Index - 1
		Loop aw - tw + 1 {
			x := A_Index - 1, s := 0
			for m in mask {
				c := ap[(y + m[2]) * aw + x + m[1] + 1], d := m[3]
				s += Max(Abs(((c >> 16) & 255) - ((d >> 16) & 255)), Abs(((c >> 8) & 255) - ((d >> 8) & 255)), Abs((c & 255) - (d & 255)))
				if (s >= bestSum)
					break
			}
			if (s < bestSum)
				bestSum := s, best.x := x, best.y := y
		}
	}
	best.mean := bestSum / mask.Length
	return best
}
; same shape as the stored picture, colours taken from the screen at (x, y); see-through pixels stay see-through
Recolour(pArea, pTpl, x, y) {
	tw := Gdip_GetImageWidth(pTpl), th := Gdip_GetImageHeight(pTpl)
	pNew := Gdip_CreateBitmap(tw, th)
	Loop th {
		j := A_Index - 1
		Loop tw {
			i := A_Index - 1
			if ((Gdip_GetPixel(pTpl, i, j) >> 24) >= 128)
				Gdip_SetPixel(pNew, i, j, Gdip_GetPixel(pArea, x + i, y + j) | 0xFF000000)
			else
				Gdip_SetPixel(pNew, i, j, 0)
		}
	}
	return pNew
}
