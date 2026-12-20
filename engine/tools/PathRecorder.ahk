; ============================================================================
;  Waggle Hub Path Recorder  (AutoHotkey v2)  -  part of Waggle Hub (GPL-3.0)
; ----------------------------------------------------------------------------
;  Records how you move in Bee Swarm Simulator and saves it as a macro path.
;
;  1. Stand where the path should start (for a walk-back path: right after the
;     macro finishes the task, e.g. in front of the Wealth Clock).
;  2. Press F6, walk the route with W A S D (Space, E, Shift, the , . PgUp PgDn
;     camera keys and I O zoom are recorded too), then press F6 again.
;  3. Click Save. The file goes into the 'paths' folder.
;
;  Walk-back paths must be named  wb-<gtc|gtb|gtp>-<location>,  e.g. wb-gtc-clock,
;  and must end the same way as a 'wf' field path: at the ramp, lined up with
;  the hive pads, camera turned back the way it was after the reset.
;
;  Speed buffs (haste, coconut haste, Haste+, bear, oil, smoothie) are read
;  from the buff bar while recording, the same way the macro's walks do, so a
;  route recorded with a buff still comes out the right length. Untick
;  "Correct for speed buffs" to use only the base speed.
; ============================================================================
#Requires AutoHotkey v2.0
#SingleInstance Force
KeyHistory 0
SetWorkingDir A_ScriptDir "\.."

#Include "%A_ScriptDir%\..\lib"
#Include "vision\Gdip_All.ahk"
#Include "vision\Gdip_ImageSearch.ahk"
#Include "roblox\Roblox.ahk"
#Include "movement\Walk.ahk"   ; DetectMovespeed(): the same buff reading the macro's walks use

; scan code -> engine key variable used in the saved path
global KeyVars := Map(
    "sc011", "FwdKey",  "sc01e", "LeftKey", "sc01f", "BackKey", "sc020", "RightKey",
    "sc039", "SC_Space", "sc012", "SC_E",   "sc02a", "SC_LShift",
    "sc033", "RotLeft", "sc034", "RotRight", "sc149", "RotUp",  "sc151", "RotDown",
    "sc017", "ZoomIn",  "sc018", "ZoomOut")
global MoveVars := Map("FwdKey", 1, "LeftKey", 1, "BackKey", 1, "RightKey", 1)

global Recording := false
global Events := []          ; {t, var, down}
global Held := Map()         ; var -> 1 while physically held
global LastPath := ""
global Speeds := []          ; {t, v}: measured movement speed while recording

; ---------------------------------------------------------------------------- GUI
G := Gui("+AlwaysOnTop", "Waggle Hub Path Recorder")
G.SetFont("s9", "Segoe UI")
G.AddText("xm w150", "Base move speed")
G.AddEdit("x+5 yp-3 w60 vSpeed", IniRead("settings\wh_config.ini", "Settings", "MoveSpeedNum", 28))
G.AddCheckbox("xm y+8 vBuffs Checked", "Correct for speed buffs (reads the buff bar)")
G.AddText("xm y+10 w150", "Save as (no .ahk)")
G.AddEdit("x+5 yp-3 w170 vName", "wb-gtc-clock")
G.AddButton("xm y+12 w110", "Record (F6)").OnEvent("Click", (*) => ToggleRecord())
G.AddButton("x+6 w110", "Save").OnEvent("Click", (*) => SavePath())
G.AddButton("x+6 w110", "Copy to clipboard").OnEvent("Click", (*) => (A_Clipboard := BuildPath(), SetStatus("Path copied to clipboard.")))
G.AddEdit("xm y+10 w346 r14 ReadOnly vPreview")
global StatusText := G.AddText("xm y+6 w346", "Press F6 in Roblox to start recording.")
G.OnEvent("Close", (*) => ExitApp())
G.Show()

F6::ToggleRecord()

for sc, var in KeyVars {
    Hotkey("~*" sc, KeyDown.Bind(var), "On")
    Hotkey("~*" sc " up", KeyUp.Bind(var), "On")
}

; ---------------------------------------------------------------------------- recording
Now() {
    static f := 0
    if !f
        DllCall("QueryPerformanceFrequency", "Int64*", &f)
    DllCall("QueryPerformanceCounter", "Int64*", &c := 0)
    return c * 1000 / f
}

InRoblox() => WinActive("ahk_exe RobloxPlayerBeta.exe") || WinActive("Roblox ahk_exe ApplicationFrameHost.exe")

KeyDown(var, *) {
    if (!Recording || !InRoblox() || Held.Has(var))   ; ignore auto-repeat
        return
    Held[var] := 1
    Events.Push({t: Now(), var: var, down: 1})
}
KeyUp(var, *) {
    if !Held.Has(var)
        return
    Held.Delete(var)
    if Recording
        Events.Push({t: Now(), var: var, down: 0})
}

ToggleRecord() {
    global Recording, Events, Held
    if !Recording {
        Events := [], Held := Map(), Speeds := []
        SetSpeedVars()
        Recording := true
        if G["Buffs"].Value
            SetTimer SampleSpeed, 100
        SetStatus("RECORDING... walk the route, then press F6 again.")
        SoundBeep 900, 120
    } else {
        Recording := false
        SetTimer SampleSpeed, 0
        for var in Held.Clone()   ; release anything still held at the end
            Events.Push({t: Now(), var: var, down: 0})
        Held := Map()
        SoundBeep 600, 120
        p := BuildPath()
        G["Preview"].Value := p
        SetStatus("Stopped. " Events.Length " key events recorded. Check the preview, then Save.")
    }
}

; ---------------------------------------------------------------------------- path generation
BuildPath() {
    speed := G["Speed"].Value
    if !IsNumber(speed) || speed <= 0
        speed := 28
    if Events.Length = 0
        return "; (nothing recorded)"

    out := "; recorded with Waggle Hub Path Recorder " FormatTime(, "yyyy-MM-dd HH:mm") " - base move speed " speed (Speeds.Length ? " - speed buffs measured (" Speeds.Length " readings, fastest " Round(MaxSpeed(), 1) ")" : "") "`n"
    moving := Map()
    prevT := Events[1].t
    for ev in Events {
        gap := ev.t - prevT
        if (gap >= 15) {
            if moving.Count
                out .= "Walk(" Round(TilesBetween(prevT, ev.t, speed), 2) ")`n"     ; tiles, same formula as the engine, with buffs counted
            else
                out .= "HyperSleep(" Round(gap) ")`n"
        }
        out .= 'Send "{" ' ev.var ' "' (ev.down ? " down" : " up") '}"`n'
        if MoveVars.Has(ev.var) {
            if ev.down
                moving[ev.var] := 1
            else if moving.Has(ev.var)
                moving.Delete(ev.var)
        }
        prevT := ev.t
    }
    return out
}

; ---------------------------------------------------------------------------- speed buffs
; The same setup the macro gives its walk scripts (waggle_engine.ahk nm_createWalk): base speed and the
; Hasty Guard / Gifted Hasty bonuses worked out from the in-game Movespeed.
SetSpeedVars() {
    global movespeed, both, hasty_guard, gifted_hasty, base_movespeed, offsetY
    movespeed := G["Speed"].Value
    if !IsNumber(movespeed) || movespeed <= 0
        movespeed := 28
    both            := (Mod(movespeed*1000, 1265) = 0) || (Mod(Round((movespeed+0.005)*1000), 1265) = 0)
    hasty_guard     := (both || Mod(movespeed*1000, 1100) < 0.00001)
    gifted_hasty    := (both || Mod(movespeed*1000, 1150) < 0.00001)
    base_movespeed  := round(movespeed / (both ? 1.265 : (hasty_guard ? 1.1 : (gifted_hasty ? 1.15 : 1))), 0)
    ; where the buff bar starts: find the game's top "Pollen" box by shape (lib\roblox\Roblox.ahk), as the engine does
    offsetY := 0
    try {
        GetRobloxClientPos()
        if (windowWidth > 0) {
            pBM := Gdip_BitmapFromScreen(windowX+windowWidth//2 "|" windowY "|60|100")
            top := WaggleFindPollenBoxTop(pBM)
            Gdip_DisposeImage(pBM)
            if (top >= 0)
                offsetY := top + 1
        }
    }
}
SampleSpeed() {
    if !Recording
        return
    try {
        v := DetectMovespeed(&s, &f)
        if (v > 0 && v < 1000)   ; 10000000 = no Roblox window
            Speeds.Push({t: Now(), v: v})
    }
}
MaxSpeed() {
    m := 0
    for x in Speeds
        m := Max(m, x.v)
    return m
}
; Tiles walked between times a and b (ms): the measured speed in force at each moment (each reading holds
; until the next one), or the base speed where there are no readings.
TilesBetween(a, b, base) {
    if !Speeds.Length
        return (b - a) * base / 4000
    d := 0, t := a, cur := base
    for x in Speeds {
        if (x.t <= a) {
            cur := x.v
            continue
        }
        if (x.t >= b)
            break
        d += (x.t - t) * cur, t := x.t, cur := x.v
    }
    d += (b - t) * cur
    return d / 4000
}

SavePath() {
    name := Trim(G["Name"].Value)
    if !RegExMatch(name, "^[\w\-]+$") {
        MsgBox "Use only letters, numbers, - and _ in the name.", "Path Recorder", 0x30
        return
    }
    if Events.Length = 0 {
        MsgBox "Record a path first (F6).", "Path Recorder", 0x30
        return
    }
    file := A_WorkingDir "\navigation\paths\" name ".ahk"
    if FileExist(file) && MsgBox(name ".ahk already exists. Replace it?", "Path Recorder", 0x34) != "Yes"
        return
    try FileDelete file
    FileAppend BuildPath(), file, "UTF-8"
    SetStatus("Saved navigation\paths\" name ".ahk - restart the macro to load it.")
}

SetStatus(t) => StatusText.Value := t
