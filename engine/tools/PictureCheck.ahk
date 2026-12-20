; Waggle Hub - picture check (diagnostic only: sends no keys or clicks and does not bring Roblox to the front)
; Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
; Takes one picture of the Roblox window and looks for every stored engine picture in it at three tolerances:
;   strict (2)  = how the engine usually searches;  medium (20);  loose (50).
; A picture found only at medium or loose has drifted: the game draws it a little differently now.
; Pictures that are not on screen (closed menus, other places) are listed as "not on screen": open that menu and run again.
; Output: settings\picturecheck\report.txt, report.csv and screen.png
#Requires AutoHotkey v2.0
#SingleInstance Force
#NoTrayIcon
SetWorkingDir A_ScriptDir "\.."
#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "vision\Gdip_ImageSearch.ahk"
#Include "roblox\Roblox.ahk"

out := A_WorkingDir "\settings\picturecheck"
DirCreate out
OnError(LogErr)
LogErr(e, *) {
	FileAppend "ERROR line " e.Line ": " e.Message " | " e.Extra "`n", A_ScriptDir "\..\settings\picturecheck\error.txt"
	ExitApp 2
}
pToken := Gdip_Startup()
bitmaps := Map(), bitmaps.CaseSense := 0
global Shrine := Map(), shrine := Shrine
groups := Map()

; load each picture set and remember which set every picture came from
LoadSet(name) {
	global bitmaps, groups
	for k in bitmaps
		if !groups.Has(k)
			groups[k] := name
}
#Include "%A_ScriptDir%\..\assets\images"
#Include "general\bitmaps.ahk"
LoadSet("general")
#Include "beemenu\bitmaps.ahk"
LoadSet("bee menu")
#Include "buffs\bitmaps.ahk"
LoadSet("buffs")
#Include "convert\bitmaps.ahk"
LoadSet("convert")
#Include "collect\bitmaps.ahk"
LoadSet("collect")
#Include "kill\bitmaps.ahk"
LoadSet("kill")
#Include "boost\bitmaps.ahk"
LoadSet("boost")
#Include "inventory\bitmaps.ahk"
#Include "inventory\waggle_bitmaps.ahk" ; [Waggle] re-captured item names
LoadSet("inventory")
#Include "reconnect\bitmaps.ahk"
LoadSet("reconnect")
#Include "fdc\bitmaps.ahk"
LoadSet("field drift")
#Include "offset\bitmaps.ahk"
LoadSet("offset")
#Include "quests\bitmaps.ahk"
LoadSet("quests")
#Include "sprinkler\bitmaps.ahk"
LoadSet("sprinkler")
#Include "stickerstack\bitmaps.ahk"
LoadSet("sticker stack")
#Include "stickerprinter\bitmaps.ahk"
LoadSet("sticker printer")
#Include "reset\bitmaps.ahk"
LoadSet("reset")
#Include "night\bitmaps.ahk"
#Include "waggle_calibrated.ahk" ; [Waggle] pictures calibrated from your own game
LoadSet("night")

; matches within the same 40 px square count as one spot
SpotKey(pos) {
	p := StrSplit(pos, ",")
	return (p.Length < 2) ? pos : (p[1] // 40) "_" (p[2] // 40)
}
hwnd := GetRobloxHWND()
if !hwnd {
	try FileDelete out "\report.txt"
	FileAppend "Roblox is not open.`n", out "\report.txt"
	ExitApp 1
}
GetRobloxClientPos(hwnd)
w := windowWidth, h := windowHeight
; whole client area through PrintWindow: works while other windows cover Roblox, nothing is activated
hbm := CreateDIBSection(w, h), hdc := CreateCompatibleDC(), obm := SelectObject(hdc, hbm)
ok := DllCall("PrintWindow", "UPtr", hwnd, "UPtr", hdc, "UInt", 3)
pScreen := Gdip_CreateBitmapFromHBITMAP(hbm)
SelectObject(hdc, obm), DeleteObject(hbm), DeleteDC(hdc)
if !ok {
	FileAppend "Could not take a picture of the Roblox window.`n", out "\report.txt"
	ExitApp 1
}
Gdip_SaveBitmapToFile(pScreen, out "\screen.png")
; hive check: the blue "Make Honey" banner atHive() looks for (only shown while standing at your own hive)
hiveSeen := -1
pH := 0
; screen offset from the Pollen box, read from the window picture (GetYOffset would bring Roblox to the front)
off := -1, fail := 1
if (pTop := Gdip_CloneBitmapArea(pScreen, w//2, 0, 60, 100))
	top := WaggleFindPollenBoxTop(pTop), Gdip_DisposeImage(pTop), fail := (top < 0), off := fail ? 0 : top + 1

if (!fail && (pH := Gdip_CloneBitmapArea(pScreen, w//2 - 150, off + 40, 350, 60)))
	hiveSeen := WaggleHiveBanner(pH), Gdip_DisposeImage(pH)
rows := [], found := [], counts := Map("strict", 0, "medium", 0, "loose", 0, "absent", 0, "skipped", 0, "noise", 0)
csv := "picture,set,result,position,width,height`n"
for name, pBM in bitmaps
{
	if !IsInteger(pBM) || pBM <= 0 {
		counts["skipped"]++
		continue
	}
	bw := Gdip_GetImageWidth(pBM), bh := Gdip_GetImageHeight(pBM)
	if (bw > w || bh > h || bw < 1) {
		counts["skipped"]++
		continue
	}
	res := "absent", pos := ""
	for v in [2, 20, 50]
	{
		pos := ""
		if (Gdip_ImageSearch(pScreen, pBM, &pos, , , , , v) = 1) {
			res := (v = 2) ? "strict" : (v = 20) ? "medium" : "loose"
			break
		}
	}
	set := groups.Has(name) ? groups[name] : "?"
	found.Push({name: name, set: set, res: res, pos: pos, w: bw, h: bh})
}
Gdip_DisposeImage(pScreen)
; tolerant matches are only leads: tiny pictures, and spots that many different pictures "match", are noise
spot := Map()
for it in found
	if (it.res = "medium" || it.res = "loose")
		k := SpotKey(it.pos), spot[k] := (spot.Has(k) ? spot[k] : 0) + 1
for it in found
{
	if ((it.res = "medium" || it.res = "loose") && (it.w * it.h < 200 || spot[SpotKey(it.pos)] >= 3))
		it.res := "noise"
	counts[it.res] := (counts.Has(it.res) ? counts[it.res] : 0) + 1
	csv .= it.name "," it.set "," it.res ",`"" it.pos "`"," it.w "," it.h "`n"
	if (it.res = "strict" || it.res = "medium" || it.res = "loose")
		rows.Push(Format("{:-8} {:-28} {:-16} at {}", it.res, it.name, it.set, it.pos))
}

rep := "Waggle Hub picture check  " FormatTime(, "yyyy-MM-dd HH:mm:ss") "`n"
rep .= "Roblox client " w " x " h ", screen offset " off (fail ? " (NOT FOUND: the screen could not be read)" : "") "`n`n"
rep .= "Hive prompt (Make Honey banner): " ((hiveSeen = 1) ? "SEEN: the engine will know you are at your hive" : (hiveSeen = 0) ? "not seen (stand at your own hive with an empty bag, then run again to test it)" : "not checked: the screen offset was not found") "`n`n"
rep .= "Found exactly (strict, as the engine searches): " counts["strict"] "`n"
rep .= "Found only with medium tolerance (drifted a little): " counts["medium"] "`n"
rep .= "Found only with loose tolerance (drifted a lot): " counts["loose"] "`n"
rep .= "Not on screen now: " counts["absent"] " (open the menu or go to the place they belong to, then run again)`n"
rep .= "Tolerant matches ignored as noise (tiny picture, or a spot many pictures match): " counts["noise"] "`n"
rep .= "Skipped (bigger than the window or not a picture): " counts["skipped"] "`n`n"
rep .= "PICTURES ON SCREEN NOW`n"
for r in rows
	rep .= r "`n"
rep .= "`nMedium and loose matches are leads, not proof: check the position against screen.png. A real one is a picture to re-capture, because the engine searches strictly and misses it.`n"
try FileDelete out "\report.txt"
try FileDelete out "\report.csv"
FileAppend rep, out "\report.txt"
FileAppend csv, out "\report.csv"
Gdip_Shutdown(pToken)
ExitApp 0
