/*
Waggle Hub hourly report renderer.
Part of the Waggle Engine (GPL-3.0). An original design for Waggle Hub: it draws the whole report
picture from the numbers StatMonitor.ahk collects and returns a GDI+ bitmap for StatMonitor to send.

Layout (2000 px wide, sized for Discord on desktop and phone):
  header (logo, name, time range) | honey overview (big numbers + honey/sec area chart)
  activity timeline (gather / convert / other) | backpack and 12-hour honey area charts
  buff heatmap (one cell per minute) | nectar bars + active buffs | planter cards
  footer: session stats, Discord bot, macro status
*/

class WagT
{
	static bgTop := 0xff0a1122, bgBottom := 0xff0c1730
	static panelTop := 0xff141f37, panelBottom := 0xff0f182c, border := 0xff1f2c49
	static text := 0xffeef3fb, muted := 0xff8d9cba, faint := 0xff53617f, track := 0xff1a2540
	static gold := 0xfff5b93b, cyan := 0xff3dd6f5, lav := 0xffb49aee, good := 0xff5bd99a, bad := 0xfff07885, slate := 0xff6b7899
	static W := 2000, M := 70
}

WagHex(c) => Format("{:08x}", c)
WagA(c, a) => (c & 0xffffff) | (a << 24)

; text: returns [x, y, w, h] of the drawn text. opts may hold Center / Right / NoWrap; font defaults to bold Segoe UI
WagText(G, text, x, y, size, color, opts := "", font := "Segoe UI", style := "Bold")
{
	pos := Gdip_TextToGraphics(G, text, "x" x " y" y " s" size " c" WagHex(color) " " style " " opts, font)
	p := StrSplit(pos, "|")
	return (p.Length >= 4) ? [p[1], p[2], p[3], p[4]] : [x, y, 0, 0]
}
WagLabel(G, text, x, y, size := 34, color := WagT.muted, opts := "") => WagText(G, text, x, y, size, color, opts, "Segoe UI Semibold", "Regular")
WagTextW(G, text, size, font := "Segoe UI", style := "Bold") => StrSplit(Gdip_TextToGraphics(G, text, "x0 y0 s" size " c00ffffff " style, font, , , 1), "|")[3]

WagFillRound(G, x, y, w, h, r, color)
{
	pBrush := Gdip_BrushCreateSolid(color), Gdip_FillRoundedRectangle(G, pBrush, x, y, w, h, Min(r, h/2, w/2)), Gdip_DeleteBrush(pBrush)
}

WagHexagon(G, cx, cy, r, color, filled := true, width := 2)
{
	pts := []
	Loop 6
		a := (30 + 60*(A_Index-1)) * 0.0174533, pts.Push([cx + r*Cos(a), cy + r*Sin(a)])
	if filled
		pBrush := Gdip_BrushCreateSolid(color), Gdip_FillPolygon(G, pBrush, pts), Gdip_DeleteBrush(pBrush)
	else
		pts.Push(pts[1]), pPen := Gdip_CreatePen(color, width), Gdip_DrawLines(G, pPen, pts), Gdip_DeletePen(pPen)
}

; rounded panel with a soft vertical gradient; title with a small hexagon mark in the accent colour
WagPanel(G, x, y, w, h, title := "", accent := 0, sub := "")
{
	pBrush := Gdip_CreateLineBrushFromRect(x, y-1, w, h+2, WagT.panelTop, WagT.panelBottom, 1)
	Gdip_FillRoundedRectangle(G, pBrush, x, y, w, h, 34), Gdip_DeleteBrush(pBrush)
	pPen := Gdip_CreatePen(WagT.border, 3), Gdip_DrawRoundedRectangle(G, pPen, x, y, w, h, 34), Gdip_DeletePen(pPen)
	if (title != "")
	{
		WagHexagon(G, x+58, y+58, 15, accent ? accent : WagT.gold)
		t := WagText(G, title, x+90, y+28, 42, WagT.text)
		if (sub != "")
			WagLabel(G, sub, x+w-46, y+38, 32, WagT.muted, "Right")
	}
}

WagPill(G, text, x, y, size, color, opts := "")
{
	tw := WagTextW(G, text, size)
	if InStr(opts, "Right")
		x -= tw + 44
	WagFillRound(G, x, y, tw+44, size*1.75, size, WagA(color, 0x2a))
	WagText(G, text, x+22, y+size*0.22, size, color)
	return tw + 44
}

; smooth area chart: vals = array of numbers (evenly spaced), lo/hi = value range
WagArea(G, x, y, w, h, vals, lo, hi, color, tension := 0.45, total := 0)
{
	n := vals.Length, total := (total >= n) ? total : n ; total = points across the full width (a partial hour stops early)
	if (n < 2)
		return
	range := (hi - lo) ? (hi - lo) : 1
	buf := Buffer(8*n)
	Loop n
	{
		v := Max(Min(vals[A_Index], hi), lo)
		NumPut("Float", x + (A_Index-1)*w/(total-1), buf, 8*(A_Index-1))
		NumPut("Float", y + h - (v-lo)/range*h, buf, 8*(A_Index-1)+4)
	}
	Gdip_SetClipRect(G, x-2, y-8, w+4, h+10)
	pPath := Gdip_CreatePath()
	DllCall("gdiplus\GdipAddPathCurve2", "Ptr", pPath, "Ptr", buf, "Int", n, "Float", tension)
	DllCall("gdiplus\GdipAddPathLine", "Ptr", pPath, "Float", x+(n-1)*w/(total-1), "Float", y+h, "Float", x, "Float", y+h)
	Gdip_ClosePathFigure(pPath)
	pBrush := Gdip_CreateLineBrushFromRect(x, y-2, w, h+4, WagA(color, 0x78), WagA(color, 0x04), 1)
	Gdip_FillPath(G, pBrush, pPath), Gdip_DeleteBrush(pBrush), Gdip_DeletePath(pPath)
	pPen := Gdip_CreatePen(color, 5)
	DllCall("gdiplus\GdipDrawCurve2", "Ptr", G, "Ptr", pPen, "Ptr", buf, "Int", n, "Float", tension)
	Gdip_DeletePen(pPen)
	Gdip_ResetClip(G)
}

; light horizontal grid with value labels on the left, time labels underneath
WagGrid(G, x, y, w, h, labels, times, every := 1)
{
	pPen := Gdip_CreatePen(0x16ffffff, 2)
	for i, lab in labels
	{
		yy := y + h*(i-1)/(labels.Length-1)
		Gdip_DrawLine(G, pPen, x, yy, x+w, yy)
		WagLabel(G, lab, x-18, yy-20, 28, WagT.faint, "Right")
	}
	Gdip_DeletePen(pPen)
	for i, t in times
		if (Mod(i-1, every) = 0)
			WagLabel(G, t, x + w*(i-1)/(times.Length-1), y+h+14, 28, WagT.faint, "Center")
}

; step value of a change-point series (Map 6-second slot -> value) at every slot 0..600
WagDense(series)
{
	out := [], cur := 0, keys := []
	for k, v in series
		keys.Push(k)
	ki := 1
	Loop 601
	{
		s := A_Index - 1
		while (ki <= keys.Length && keys[ki] <= s)
			cur := series[keys[ki]], ki++
		out.Push((cur = "") ? 0 : cur)
	}
	return out
}

WaggleRenderReport(d)
{
	; [Waggle] landscape, two columns side by side, so Discord shows it large (a tall picture shrinks to a strip).
	; Inside a column, M is the column's left edge and W-M its right edge, so each section draws as before.
	M := WagT.M, CW := WagT.W - 2*M, GAP := 60
	W := 2*M + 2*CW + GAP, IMGW := W
	ML := M, MR := M + CW + GAP
	leftEnd := 310 + 760 + 40 + 450 + 40 + 470
	rightEnd := 310 + (160 + d["buffs"].Length*60 + 70) + 40 + 520
	rowY := Max(leftEnd, rightEnd) + 50
	H := rowY + 600 + 110
	pBMR := Gdip_CreateBitmap(W, H)
	G := Gdip_GraphicsFromImage(pBMR)
	Gdip_SetSmoothingMode(G, 4), Gdip_SetInterpolationMode(G, 7)

	; BACKGROUND: deep navy gradient with a faint honeycomb
	pBrush := Gdip_CreateLineBrushFromRect(0, -1, W, H+2, WagT.bgTop, WagT.bgBottom, 1)
	Gdip_FillRectangle(G, pBrush, 0, 0, W, H), Gdip_DeleteBrush(pBrush)
	r := 56, dx := r*1.7320508, dy := r*1.5
	Loop Ceil(H/dy)+1
	{
		row := A_Index-1
		Loop Ceil(W/dx)+2
			WagHexagon(G, (A_Index-1)*dx + (Mod(row, 2) ? dx/2 : 0), row*dy, r-4, 0x0bffffff, false, 2)
	}

	; HEADER
	icon := A_WorkingDir "\..\assets\icon.png"
	if FileExist(icon) && (pIcon := Gdip_CreateBitmapFromFile(icon))
		Gdip_DrawImage(G, pIcon, M, 52, 176, 176), Gdip_DisposeImage(pIcon)
	else
		WagHexagon(G, M+88, 140, 86, WagT.gold)
	WagText(G, "Waggle Hub", M+206, 50, 92, WagT.text)
	WagLabel(G, d["test"] ? "TEST REPORT  ·  LIVE DATA" : "HOURLY HONEY ANALYTICS", M+212, 180, 36, d["test"] ? WagT.gold : WagT.cyan)
	WagText(G, d["range"], W-M, 62, 66, WagT.gold, "Right")
	WagLabel(G, d["date"], W-M, 166, 38, WagT.muted, "Right")
	pBrush := Gdip_CreateLineBrushFromRect(M, 268, IMGW-2*M, 6, WagA(WagT.gold, 0xd0), WagA(WagT.cyan, 0x10), 0)
	Gdip_FillRectangle(G, pBrush, M, 268, IMGW-2*M, 5), Gdip_DeleteBrush(pBrush)

	; ===== LEFT COLUMN
	M := ML, W := 2*M + CW
	; HONEY OVERVIEW
	y := 310, ph := 760
	WagPanel(G, M, y, CW, ph)
	lx := M + 60
	WagLabel(G, d["test"] ? "HONEY THIS HOUR SO FAR" : "HONEY THIS HOUR", lx, y+52, 36)
	WagText(G, d["honey_earned_F"], lx-6, y+92, 150, WagT.gold)
	up := d["hour_increase"]
	if (up = -1)
		WagPill(G, d["test"] ? "Test report  ·  this hour so far" : "First report of this run", lx, y+300, 34, WagT.cyan)
	else
		WagPill(G, (up ? "▲  Up" : "▼  Down") " from the hour before", lx, y+300, 34, up ? WagT.good : WagT.bad)
	pPen := Gdip_CreatePen(WagT.border, 3), Gdip_DrawLine(G, pPen, lx, y+400, lx+640, y+400), Gdip_DeletePen(pPen)
	rows := [["Hourly average", d["honey_average_F"], d["honey_change"]], ["Session honey", d["session_total_F"], ""], ["Current honey", d["current_honey_F"], ""]]
	for i, rr in rows
	{
		yy := y + 430 + (i-1)*104
		WagLabel(G, rr[1], lx, yy+18, 34)
		t := WagText(G, rr[2], lx+640, yy, 64, WagT.text, "Right")
		if (rr[3] != "")
			WagText(G, rr[3], lx+640-t[3]-16, yy+22, 34, InStr(rr[3], "-") ? WagT.bad : InStr(rr[3], "+0") ? WagT.muted : WagT.good, "Right")
	}
	; honey per second chart
	chx := M + 900, chw := CW - 900 - 60, chy := y + 150, chh := 470
	WagHexagon(G, chx-70+8, y+68, 13, WagT.gold)
	WagText(G, "Honey per second", chx-46, y+40, 42, WagT.text)
	WagLabel(G, "peak " d["peak_rate_F"] "/s", W-M-60, y+50, 32, WagT.muted, "Right")
	hi := d["rate_hi"]
	WagGrid(G, chx+70, chy, chw-70, chh, [FormatNumber(hi), FormatNumber(hi*3/4), FormatNumber(hi/2), FormatNumber(hi/4), "0"], d["times"])
	WagArea(G, chx+70, chy, chw-70, chh, d["rate_vals"], 0, hi, WagT.gold, , d["total"])

	; ACTIVITY TIMELINE
	y += ph + 40, ph := 450
	WagPanel(G, M, y, CW, ph, "Activity", WagT.cyan, d["window"])
	bx := M+60, bw := CW-120, by := y+130, bh := 96
	pPath := WagRoundPath(bx, by, bw, bh, 26)
	Gdip_SetClipPath(G, pPath)
	pBrush := Gdip_BrushCreateSolid(WagT.track), Gdip_FillRectangle(G, pBrush, bx, by, bw, bh), Gdip_DeleteBrush(pBrush)
	for seg in d["segments"]
	{
		col := (seg[3] = 1) ? WagT.cyan : (seg[3] = 2) ? WagT.gold : WagT.slate
		pBrush := Gdip_BrushCreateSolid(col)
		Gdip_FillRectangle(G, pBrush, bx + seg[1]/3600*bw, by, Max((seg[2]-seg[1])/3600*bw, 1.5), bh)
		Gdip_DeleteBrush(pBrush)
	}
	Gdip_ResetClip(G), Gdip_DeletePath(pPath)
	for i, t in d["times"]
		WagLabel(G, t, bx + bw*(i-1)/6, by+bh+12, 28, WagT.faint, "Center")
	names := [["Gathering", WagT.cyan, "Gather"], ["Converting", WagT.gold, "Convert"], ["Other", WagT.slate, "Other"]]
	colw := bw/3
	for i, nm in names
	{
		xx := bx + (i-1)*colw
		WagFillRound(G, xx, y+300, 30, 30, 8, nm[2])
		WagLabel(G, nm[1], xx+46, y+292, 34, WagT.muted)
		WagText(G, d["hour_" nm[3] "_F"], xx+46, y+336, 50, WagT.text)
		WagText(G, d["hour_" nm[3] "_P"], xx+colw-40, y+346, 40, nm[2], "Right")
	}

	; BACKPACK + 12 HOURS
	y += ph + 40, ph := 470, hw := (CW-40)//2
	WagPanel(G, M, y, hw, ph, "Backpack", WagT.cyan, "fill level")
	WagGrid(G, M+150, y+130, hw-200, 250, ["100%", "50%", "0%"], d["times"], 2)
	WagArea(G, M+150, y+130, hw-200, 250, d["bag_vals"], 0, 100, WagT.cyan, , d["total"])
	x2 := M + hw + 40
	WagPanel(G, x2, y, hw, ph, "Last 12 hours", WagT.lav, "total honey")
	lo := d["h12_lo"], hi := d["h12_hi"]
	WagGrid(G, x2+170, y+130, hw-220, 250, [FormatNumber(hi), FormatNumber((hi+lo)/2), FormatNumber(lo)], d["times_12h"], 2)
	WagArea(G, x2+170, y+130, hw-220, 250, d["h12_vals"], lo, hi, WagT.lav)

	; ===== RIGHT COLUMN
	M := MR, W := 2*M + CW
	; BUFF HEATMAP
	y := 310, rowh := 60, ph := 160 + d["buffs"].Length*rowh + 70
	WagPanel(G, M, y, CW, ph, "Buff uptime", WagT.lav, "each cell = 1 minute")
	gx := M + 350, gw := CW - 350 - 380, cellw := gw/60
	WagLabel(G, "while gathering", W-M-50, y+112, 28, WagT.faint, "Right")
	for i, b in d["buffs"]
	{
		yy := y + 160 + (i-1)*rowh
		if bitmaps_has(b["icon"])
			Gdip_DrawImage(G, bitmaps_get(b["icon"]), M+50, yy+4, 48, 48)
		WagLabel(G, b["name"], M+116, yy+8, 32, WagT.text)
		Loop 60
		{
			v := b["cells"][A_Index]
			a := (v <= 0) ? 0 : Round(0x38 + Min(v, 1)*0xc7)
			WagFillRound(G, gx + (A_Index-1)*cellw + 1.5, yy+6, cellw-3, rowh-14, 5, a ? WagA(b["color"], a) : 0xff16203a)
		}
		if b.Has("parts")
		{
			xx := W-M-50
			Loop b["parts"].Length
			{
				p := b["parts"][b["parts"].Length - A_Index + 1]
				t := WagText(G, p[1], xx, yy+10, 29, p[2], "Right")
				xx -= t[3] + 10
			}
		}
		else
			WagText(G, b["avg"], W-M-50, yy+6, 36, b["color"], "Right")
	}
	for i, t in d["times"]
		WagLabel(G, t, gx + gw*(i-1)/6, y+160+d["buffs"].Length*rowh+10, 28, WagT.faint, "Center")

	; NECTAR + ACTIVE BUFFS
	y += ph + 40, ph := 520, nw := 1150
	WagPanel(G, M, y, nw, ph, "Nectar", WagT.good, "striped = from planters")
	for i, n in d["nectar"]
	{
		yy := y + 130 + (i-1)*74
		if bitmaps_has(n["icon"])
			Gdip_DrawImage(G, bitmaps_get(n["icon"]), M+50, yy, 50, 50)
		WagLabel(G, n["name"], M+116, yy+6, 32, WagT.text)
		tx := M+400, tw := nw-400-210
		WagFillRound(G, tx, yy+12, tw, 28, 14, WagT.track)
		if (n["now"] + n["proj"] > 0)
		{
			pBrush := Gdip_BrushCreateHatch(WagA(n["color"], 0xb0), WagA(n["color"], 0x40), 34)
			Gdip_FillRoundedRectangle(G, pBrush, tx, yy+12, Max(tw*(n["now"]+n["proj"])/100, 28), 28, 14), Gdip_DeleteBrush(pBrush)
		}
		if (n["now"] > 0)
			WagFillRound(G, tx, yy+12, Max(tw*n["now"]/100, 28), 28, 14, n["color"])
		t := WagText(G, n["now"] "%", M+nw-50, yy+2, 40, n["color"], "Right")
		if n["proj"]
			WagLabel(G, "+" Round(n["proj"]) "%", M+nw-50-t[3]-12, yy+10, 30, WagA(n["color"], 0xb0), "Right")
	}
	x2 := M + nw + 40, aw := CW - nw - 40
	WagPanel(G, x2, y, aw, ph, "Active buffs", WagT.gold)
	for i, a in d["active"]
	{
		col := Mod(i-1, 3), rw := (i <= 3) ? 0 : 1
		ix := x2 + 60 + col*((aw-120)/3) + ((rw && d["active"].Length = 5) ? (aw-120)/6 : 0)
		iy := y + 120 + rw*190
		if bitmaps_has(a["icon"])
			Gdip_DrawImage(G, bitmaps_get(a["icon"]), ix+28, iy, 110, 110, , , , , a["on"] ? 1 : 0.28)
		WagText(G, a["value"], ix+83, iy+112, 36, a["on"] ? WagT.text : WagT.faint, "Center")
	}

	; ===== BOTTOM ROW: planters (left), session / Discord / macro (right)
	M := ML, W := 2*M + CW
	; PLANTERS
	y := rowY
	WagHexagon(G, M+16, y+28, 15, WagT.good)
	WagText(G, "Planters", M+48, y, 42, WagT.text)
	y += 80, ph := 520, pw := (CW-2*40)/3
	for i, p in d["planters"]
	{
		px := M + (i-1)*(pw+40)
		WagPanel(G, px, y, pw, ph)
		cy := y + 60 ; content centred in the taller card
		if (p["name"] = "None")
		{
			WagHexagon(G, px+pw/2, cy+150, 70, WagT.border, false, 4)
			WagLabel(G, "Empty slot", px+pw/2, cy+250, 36, WagT.faint, "Center")
			continue
		}
		if bitmaps_has(p["name"])
			Gdip_DrawImage(G, bitmaps_get(p["name"]), px+36, cy+40, 160, 160)
		WagText(G, p["field"], px+220, cy+52, 46, WagT.text)
		if bitmaps_has(p["nectar"])
			Gdip_DrawImage(G, bitmaps_get(p["nectar"]), px+222, cy+126, 44, 44)
		WagLabel(G, p["nectar"], px+278, cy+130, 32, WagT.muted)
		WagLabel(G, "GROWTH", px+36, cy+232, 30, WagT.muted)
		WagText(G, p["growth"] "%", px+pw-36, cy+220, 46, WagT.good, "Right")
		WagFillRound(G, px+36, cy+290, pw-72, 24, 12, WagT.track)
		(p["growth"] > 0) && WagFillRound(G, px+36, cy+290, Max((pw-72)*p["growth"]/100, 24), 24, 12, WagT.good)
		WagLabel(G, p["left"], px+36, cy+332, 32, (p["left"] = "Ready") ? WagT.gold : WagT.text)
	}

	; FOOTER: session stats | Discord | macro
	M := MR, W := 2*M + CW
	y := rowY, ph := 600
	WagPanel(G, M, y, CW, ph)
	colw := CW/3
	pPen := Gdip_CreatePen(WagT.border, 3)
	Loop 2
		Gdip_DrawLine(G, pPen, M + A_Index*colw, y+40, M + A_Index*colw, y+ph-40)
	Gdip_DeletePen(pPen)
	; session
	fx := M+50
	WagHexagon(G, fx+8, y+58, 13, WagT.gold), WagText(G, "Session", fx+34, y+30, 40, WagT.text)
	WagLabel(G, d["session_time_F"], fx+colw-100, y+40, 32, WagT.muted, "Right")
	for i, s in d["stats"]
	{
		yy := y + 120 + (i-1)*72
		WagLabel(G, s[1], fx, yy, 32)
		t := WagText(G, s[2], fx+colw-200, yy-4, 40, WagT.text, "Right")
		if (s[3] > 0)
			WagText(G, "+" s[3], fx+colw-185, yy+4, 28, (s[1] = "Disconnects") ? WagT.bad : WagT.good)
	}
	; discord
	fx := M+colw+50, b := d["bot"]
	WagHexagon(G, fx+8, y+58, 13, WagT.lav), WagText(G, "Discord", fx+34, y+30, 40, WagT.text)
	WagFillRound(G, fx, y+136, 30, 30, 15, b["color"])
	WagText(G, b["state"], fx+46, y+118, 44, b["color"])
	brow := [["Posts sent", b["posts"]], ["Failed", b["fails"]], ["Last post", b["last"]], ["Response", b["ms"]]]
	for i, s in brow
	{
		yy := y + 210 + (i-1)*72
		WagLabel(G, s[1], fx, yy, 32)
		WagText(G, s[2], fx+colw-100, yy-4, 40, (s[1] = "Failed" && s[2] > 0) ? WagT.gold : WagT.text, "Right")
	}
	; macro
	fx := M+2*colw+50
	WagHexagon(G, fx+8, y+58, 13, WagT.cyan), WagText(G, "Macro", fx+34, y+30, 40, WagT.text)
	mrow := [["Field", d["field"]], ["Hive slot", d["hive"]], ["Honey reading", d["ocr"]], ["Windows", d["os"]]]
	for i, s in mrow
	{
		yy := y + 120 + (i-1)*72
		WagLabel(G, s[1], fx, yy, 32)
		WagText(G, s[2], fx+colw-100, yy-4, (s[1] = "Windows") ? 32 : 40, (s[1] = "Field") ? WagT.gold : WagT.text, "Right")
	}

	; signature line
	sig := "Waggle Hub  ·  report made " FormatTime(A_Now, "HH:mm") "  ·  StatMonitor v" d["version"]
	WagLabel(G, sig, (IMGW - WagTextW(G, sig, 30, "Segoe UI Semibold", "Regular"))/2, y+ph+34, 30, WagT.faint, "NoWrap")

	Gdip_DeleteGraphics(G)
	return pBMR
}

WagRoundPath(x, y, w, h, r)
{
	pPath := Gdip_CreatePath()
	DllCall("gdiplus\GdipAddPathArc", "Ptr", pPath, "Float", x, "Float", y, "Float", 2*r, "Float", 2*r, "Float", 180, "Float", 90)
	DllCall("gdiplus\GdipAddPathArc", "Ptr", pPath, "Float", x+w-2*r, "Float", y, "Float", 2*r, "Float", 2*r, "Float", 270, "Float", 90)
	DllCall("gdiplus\GdipAddPathArc", "Ptr", pPath, "Float", x+w-2*r, "Float", y+h-2*r, "Float", 2*r, "Float", 2*r, "Float", 0, "Float", 90)
	DllCall("gdiplus\GdipAddPathArc", "Ptr", pPath, "Float", x, "Float", y+h-2*r, "Float", 2*r, "Float", 2*r, "Float", 90, "Float", 90)
	Gdip_ClosePathFigure(pPath)
	return pPath
}

bitmaps_has(k)
{
	global bitmaps
	return (k != "") && bitmaps.Has("pBM" k) && bitmaps["pBM" k]
}
bitmaps_get(k)
{
	global bitmaps
	return bitmaps["pBM" k]
}
