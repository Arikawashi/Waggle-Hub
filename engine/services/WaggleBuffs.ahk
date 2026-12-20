; ============================================================================
;  Waggle Hub buff reader (WaggleBuffs.ahk), used by StatMonitor.ahk
;  Copyright (C) Waggle Hub contributors. GPL-3.0, see LICENSE.md.
;
;  WagReadBuffs(pStrip, width) reads the buff bar: pStrip is a GDI+ picture of
;  the 50 pixels under the game's top bar (the whole game width). It returns
;  a Map buff name -> value (0 = not active). Values:
;    on / off buffs ......... 1 or 0
;    stacking buffs ......... 1 to 10 (the small number on the tile)
;    blessing, inspire ...... the two-digit number (blessing up to 100, inspire up to 50)
;    nectars ................ 0 to 100 (how full the tile is), bloat 1.00 to 6.00
;    tide blessing .......... 1.01 to 1.20
;  The tile pictures and digits come from assets\images\statmonitor\bitmaps.ahk
;  (buff_bitmaps and buff_characters).
; ============================================================================

; every buff the report knows, in the order the report uses
WagBuffNames() => ["haste", "melody", "redboost", "blueboost", "whiteboost", "focus", "bombcombo", "balloonaura", "clock"
	, "jbshare", "babylove", "inspire", "bear", "pollenmark", "honeymark", "festivemark", "popstar", "comforting", "motivating"
	, "satisfying", "refreshing", "invigorating", "blessing", "bloat", "guiding", "mondo", "reindeerfetch", "tideblessing"]

WagReadBuffs(pStrip, width) {
	got := Map(), got.CaseSense := 0
	for name in WagBuffNames()
		got[name] := 0

	; on / off: [tile, shades of colour allowed]
	for b in [["jbshare", 0], ["babylove", 0], ["festivemark", 6], ["guiding", 10]]
		got[b[1]] := WagSeek(pStrip, buff_bitmaps["pBM" b[1]], &x, &y, 0, 30, 0, 0, b[2], 7) ? 1 : 0

	; bear morph: any of the seven bears
	for bear in ["Brown", "Black", "Panda", "Polar", "Gummy", "Science", "Mother"]
		if WagSeek(pStrip, buff_bitmaps["pBMBear" bear], &x, &y, 0, 43, 0, 45, 8, 2) {
			got["bear"] := 1
			break
		}

	; stacking tiles with the number at the bottom left
	for name in ["focus", "bombcombo", "balloonaura", "clock", "honeymark", "pollenmark", "reindeerfetch"] {
		mark := InStr(name, "mark")
		if WagSeek(pStrip, buff_bitmaps["pBM" name], &x, &y, 0, mark ? 20 : 30, 0, 50, mark ? 6 : 0, 7)
			got[name] := WagStack(pStrip, x - 20, 15, x, 50)
	}

	; Mondo: its number sits to the right of the tile
	if WagSeek(pStrip, buff_bitmaps["pBMmondo"], &x, &y, 0, 20, 0, 46, 21, 7)
		got["mondo"] := WagStack(pStrip, x + 16, 20, x + 36, 46)

	; haste and melody share a tile shape; melody has a note on it. Up to three such tiles side by side.
	from := 0
	Loop 3 {
		if !WagSeek(pStrip, buff_bitmaps["pBMHaste"], &x, &y, from, 30, 0, 0, 0, 6)
			break
		if WagSeek(pStrip, buff_bitmaps["pBMMelody"], &mx, &my, x + 2, 15, x + 34, 40, 12, 1)
			got["melody"] := 1
		else if !got["haste"]
			got["haste"] := WagStack(pStrip, x + 6, 15, x + 44, 50)
		from := x + 44
	}

	; field boosts: up to three tiles, read from the right; the tile's colour says which boost
	got["redboost"] := got["blueboost"] := got["whiteboost"] := 0
	right := width
	Loop 3 {
		if !WagSeek(pStrip, buff_bitmaps["pBMBoost"], &x, &y, 0, 30, right, 0, 0, 7)
			break
		kind := WagTileColour(pStrip, x - 30, 15, x - 4, 34, 0xffe46156) ? "redboost"
			: WagTileColour(pStrip, x - 30, 15, x - 4, 34, 0xff56a4e4) ? "blueboost" : "whiteboost"
		got[kind] := WagStack(pStrip, x - 20, 15, x, 50)
		right := x - (2 * y - 53)            ; skip this tile (its width follows from where it was found)
	}

	; two-digit numbers
	if WagSeek(pStrip, buff_bitmaps["pBMBlessingx100"], &x, &y, 0, 20, 0, 0, 21, 6)
		got["blessing"] := 100
	else if WagSeek(pStrip, buff_bitmaps["pBMblessing"], &x, &y, 0, 20, 0, 0, 21, 6)
		got["blessing"] := WagNumber(pStrip, x + 8, x + 36, 100)
	if WagSeek(pStrip, buff_bitmaps["pBMinspire"], &x, &y, 0, 20, 0, 0, 0, 7)
		got["inspire"] := WagNumber(pStrip, x - 20, x, 50)

	; tiles that fill up from the bottom: nectars (0-100) and bloat (1-6)
	for name in ["bloat", "comforting", "motivating", "satisfying", "refreshing", "invigorating"] {
		if !WagSeek(pStrip, buff_bitmaps["pBM" name], &x, &y, 0, 30, 0, 0, 0, 6)
			continue
		if !WagSeek(pStrip, buff_bitmaps["pBM" name], &x2, &top, x, 6, x + 38, 44, 0, 1)
			continue
		fill := Min((44 - top) / 38, 1)
		got[name] := (name = "bloat") ? Round(fill * 5 + 1, 2) : Round(fill * 100)
	}

	; tide blessing: a light blue line rises with the multiplier
	if WagSeek(pStrip, buff_bitmaps["pBMtideblessing"], &x, &y, 0, 30, 0, 0, 0, 6) {
		line := Gdip_CreateBitmap(36, 1)
		Gdip_SetPixel(line, 0, 0, 0xff91c2fd), Gdip_SetPixel(line, 35, 0, 0xff91c2fd)
		if WagSeek(pStrip, line, &lx, &ly, x - 16, 6, x + 36, 44, 0, 1)
			got["tideblessing"] := Round(1.01 + 0.19 * (44.3 - ly) / 38, 2)
		Gdip_DisposeImage(line)
	}
	return got
}

; finds a picture; x, y = where it is. Search areas of 0 mean "to the edge".
WagSeek(pHay, pNeedle, &x, &y, x1, y1, x2, y2, shades, direction) {
	if (x1 < 0 || y1 < 0)
		return False
	if (Gdip_ImageSearch(pHay, pNeedle, &where, x1, y1, x2, y2, shades, , direction) != 1)
		return False
	p := StrSplit(where, ","), x := Integer(p[1]), y := Integer(p[2])
	return True
}

; the stack number on a tile: 2-9 as shown, a "1" means 10 (the 1 of 10), no number means 1
WagStack(pHay, x1, y1, x2, y2) {
	Loop 8 {
		digit := 10 - A_Index                       ; 9 down to 2
		if WagSeek(pHay, buff_characters[digit], &x, &y, x1, y1, x2, y2, 0, 1)
			return digit
	}
	return WagSeek(pHay, buff_characters[1], &x, &y, x1, y1, x2, y2, 0, 1) ? 10 : 1
}

; true when the tile has two pixels of this colour (the boost tiles are red, blue or white)
WagTileColour(pHay, x1, y1, x2, y2, argb) {
	if (x1 < 0 || y1 < 0)
		return False
	dot := Gdip_CreateBitmap(1, 2), g := Gdip_GraphicsFromImage(dot)
	Gdip_GraphicsClear(g, argb), Gdip_DeleteGraphics(g)
	n := Gdip_ImageSearch(pHay, dot, , x1, y1, x2, y2, 20, , , 2)
	Gdip_DisposeImage(dot)
	return n = 2
}

; a number of up to three digits between x1 and x2: every digit is found with its position and read left to right.
; "1" and "3" also match inside "4" and "8", so a 1 just right of a 4 and a 3 just right of an 8 are skipped.
WagNumber(pHay, x1, x2, cap) {
	if (x1 < 0)
		return 1
	at := Map()
	for digit in [9, 8, 7, 6, 5, 4, 2, 0, 1, 3] {
		where := ""
		Gdip_ImageSearch(pHay, buff_characters[digit], &where, x1, 15, x2, 50, 1, , 5, 5, , "`n")
		Loop Parse where, "`n" {
			if !(A_Index & 1) || (A_LoopField = "")
				continue
			px := Integer(A_LoopField)
			if (digit = 1 && at.Has(px - 5) && at[px - 5] = 4) || (digit = 3 && at.Has(px - 1) && at[px - 1] = 8)
				continue
			at[px] := digit
		}
	}
	text := ""
	for px, digit in at                          ; Map keys come out in order, so left to right
		text .= digit
	return (text = "") ? 1 : Min(Integer(text), cap)
}
