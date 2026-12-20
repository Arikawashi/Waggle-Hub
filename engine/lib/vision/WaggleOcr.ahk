/***********************************************************
* @description: Waggle Hub - reads the words in a small piece of the game screen
*               with the text recognition built into Windows (Windows.Media.Ocr).
*               Based on the ocr() helper in StatMonitor.ahk (GPL-3.0; credits in THIRD_PARTY_NOTICES.md).
*               Never shows a dialog and never exits: on any problem it returns "".
* @license GPL-3.0 (part of the Waggle Engine)
***********************************************************/

; Returns the text found in a GDI+ bitmap (lines joined by `n), or "" if it can't be read.
; The picture is enlarged first (scale) because game prompts are small.
; lineTops (optional): filled with the top of each line in the original picture's pixels, same order as the text lines
WagOcrBitmap(pBM, scale := 3, &lineTops := "")
{
	static engine := 0, decoderStatics := 0, maxDim := 0, unavailable := 0
	if unavailable
		return ""
	if !engine
	{
		try
		{
			decoderStatics := WagOcrFactory("Windows.Graphics.Imaging.BitmapDecoder", "{438CCB26-BCEF-4E95-BAD6-23A822E58D01}")
			engineStatics := WagOcrFactory("Windows.Media.Ocr.OcrEngine", "{5BFFA85A-3384-3540-9940-699120D428A8}")
			ComCall(6, engineStatics, "uint*", &maxDim) ; get_MaxImageDimension
			; the game is in English, so use an English reader when Windows has one, else the user's languages
			languageFactory := WagOcrFactory("Windows.Globalization.Language", "{9B0252AC-0C27-44F8-B792-9793FB66C63E}")
			hs := WagOcrHString("en-US")
			try ComCall(6, languageFactory, "ptr", hs, "ptr*", &language := 0) ; CreateLanguage
			DllCall("Combase.dll\WindowsDeleteString", "ptr", hs)
			if language
				try ComCall(9, engineStatics, "ptr", language, "ptr*", &engine) ; TryCreateFromLanguage
			if !engine
				ComCall(10, engineStatics, "ptr*", &engine) ; TryCreateFromUserProfileLanguages
			if !engine
				throw Error("no OCR language")
		}
		catch
		{
			unavailable := 1, engine := 0
			return ""
		}
	}

	text := "", pBig := hBM := pStream := pRAS := 0, lineTops := []
	try
	{
		w := Gdip_GetImageWidth(pBM) * scale, h := Gdip_GetImageHeight(pBM) * scale
		if (w > maxDim || h > maxDim)
			scale := 1, w := Gdip_GetImageWidth(pBM), h := Gdip_GetImageHeight(pBM)
		pBig := Gdip_CreateBitmap(w, h), G := Gdip_GraphicsFromImage(pBig)
		Gdip_SetInterpolationMode(G, 7)
		Gdip_DrawImage(G, pBM, 0, 0, w, h)
		Gdip_DeleteGraphics(G)
		hBM := Gdip_CreateHBITMAPFromBitmap(pBig)

		; HBITMAP -> IStream (as a .bmp) -> IRandomAccessStream
		DllCall("Ole32\CreateStreamOnHGlobal", "ptr", 0, "int", 1, "ptr*", &pStream)
		sz := 8 + A_PtrSize * 2, desc := Buffer(sz, 0)
		NumPut("uint", sz, "uint", 1, "ptr", hBM, desc) ; PICTYPE_BITMAP
		DllCall("OleAut32\OleCreatePictureIndirect", "ptr", desc, "ptr", WagOcrGuid("{7BF80980-BF32-101A-8BBB-00AA00300CAB}"), "int", 0, "ptr*", &pPicture := 0)
		ComCall(15, pPicture, "ptr", pStream, "int", 1, "int*", &size := 0) ; IPicture::SaveAsFile
		ObjRelease(pPicture)
		DllCall("ShCore\CreateRandomAccessStreamOverStream", "ptr", pStream, "uint", 0, "ptr", WagOcrGuid("{905A0FE1-BC53-11DF-8C49-001E4FC686DA}"), "ptr*", &pRAS)

		ComCall(14, decoderStatics, "ptr", pRAS, "ptr*", &decoder := 0) ; CreateAsync
		WagOcrWait(&decoder)
		frame := ComObjQuery(decoder, "{FE287C9A-420C-4963-87AD-691436E08383}") ; IBitmapFrameWithSoftwareBitmap
		ComCall(6, frame, "ptr*", &softBitmap := 0) ; GetSoftwareBitmapAsync
		WagOcrWait(&softBitmap)
		ComCall(6, engine, "ptr", softBitmap, "ptr*", &result := 0) ; RecognizeAsync
		WagOcrWait(&result)
		ComCall(6, result, "ptr*", &lines := 0) ; get_Lines
		ComCall(7, lines, "int*", &count := 0)
		loop count
		{
			ComCall(6, lines, "int", A_Index - 1, "ptr*", &line := 0)
			ComCall(7, line, "ptr*", &hText := 0)
			buf := DllCall("Combase.dll\WindowsGetStringRawBuffer", "ptr", hText, "uint*", &len := 0, "ptr")
			text .= StrGet(buf, "UTF-16") "`n"
			top := -1
			try {
				ComCall(6, line, "ptr*", &words := 0) ; get_Words
				ComCall(6, words, "int", 0, "ptr*", &word := 0) ; first word
				rect := Buffer(16, 0), ComCall(6, word, "ptr", rect) ; get_BoundingRect
				top := Round(NumGet(rect, 4, "float") / scale)
				ObjRelease(word), ObjRelease(words)
			}
			lineTops.Push(top)
			ObjRelease(line)
		}
		try ComCall(6, ComObjQuery(softBitmap, "{30D5A829-7FA4-4026-83BB-D75BAE4EA99E}")) ; IClosable::Close
		ObjRelease(lines), ObjRelease(result), ObjRelease(softBitmap), ObjRelease(decoder)
	}
	catch
		text := ""
	if pRAS
	{
		try ComCall(6, ComObjQuery(pRAS, "{30D5A829-7FA4-4026-83BB-D75BAE4EA99E}"))
		ObjRelease(pRAS)
	}
	if pStream
		ObjRelease(pStream)
	if hBM
		DllCall("DeleteObject", "ptr", hBM)
	if pBig
		Gdip_DisposeImage(pBig)
	return text
}

; [Waggle] The blue banner at a hive is also what other players' prompts look like
; ("Send Trade Request to <name>" when you stand next to someone at their hive),
; so a colour match alone is not proof that this is your hive. Read the words:
; only your own hive says "Make Honey" / "Collect Pollen".
; pBM = the 350x60 area atHive() captures. Returns 1 or 0.
WaggleBannerIsMine(pBM)
{
	t := WagOcrBitmap(pBM)
	return (t ~= "i)honey|pollen") && !(t ~= "i)trade|request|claim") ? 1 : 0
}

WagOcrFactory(name, iid)
{
	hs := WagOcrHString(name)
	r := DllCall("Combase.dll\RoGetActivationFactory", "ptr", hs, "ptr", WagOcrGuid(iid), "ptr*", &factory := 0)
	DllCall("Combase.dll\WindowsDeleteString", "ptr", hs)
	if (r != 0 || !factory)
		throw Error("RoGetActivationFactory failed for " name)
	return factory
}

WagOcrHString(str)
{
	DllCall("Combase.dll\WindowsCreateString", "wstr", str, "uint", StrLen(str), "ptr*", &hs := 0)
	return hs
}

WagOcrGuid(str)
{
	guid := Buffer(16)
	if DllCall("ole32\CLSIDFromString", "wstr", str, "ptr", guid)
		throw Error("bad GUID " str)
	return guid
}

; waits (up to 3 s) for a Windows async call, then swaps the operation for its result
WagOcrWait(&obj)
{
	info := ComObjQuery(obj, "{00000036-0000-0000-C000-000000000046}") ; IAsyncInfo
	start := A_TickCount
	loop
	{
		ComCall(7, info, "uint*", &status := 0) ; get_Status
		if (status = 1)
			break
		if (status > 1 || A_TickCount - start > 3000)
			throw Error("OCR async step failed")
		Sleep 10
	}
	ComCall(8, obj, "ptr*", &res := 0) ; GetResults
	ObjRelease(obj)
	obj := res
}
