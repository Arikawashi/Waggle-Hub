; [Waggle] Pictures calibrated from the user's own game by tools\Calibrate.ahk (stand at your hive, Tools > Calibrate).
; Each assets\images\calibrated\<name>.png replaces the stored picture of the same name. Delete the folder (or run
; Calibrate.ahk -reset) to go back to the stored pictures. Included after all other picture sets.
Loop Files A_ScriptDir "\..\assets\images\calibrated\*.png"
{
	if (pCal := Gdip_CreateBitmapFromFile(A_LoopFileFullPath))
		bitmaps[SubStr(A_LoopFileName, 1, -4)] := pCal
}