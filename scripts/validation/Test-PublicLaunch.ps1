# ============================================================================
#  Waggle Hub: launch test of a public release, in isolation.
#  Usage:  powershell -File scripts\validation\Test-PublicLaunch.ps1 -Zip releases\Public\Waggle-Hub-<version>.zip
#  Unpacks the zip into an empty temporary folder (no settings, nothing shared with your own copy), opens
#  "Waggle Hub.exe" there and checks: the Public Edition program starts from that folder, the engine starts from that
#  folder's engine and makes fresh default settings, the window has no Waggle AI entry, a setting saves and loads
#  (hive slot), the Motion preference saves at once, and closing closes the engine. Then the folder is deleted.
#  The macro is never started. Refuses while any Waggle Hub is open (both use the same lock and hotkeys).
# ============================================================================
param([Parameter(Mandatory)][string]$Zip)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.IO.Compression.FileSystem
$results = New-Object System.Collections.Generic.List[string]; $fails = 0
function Check($name, [bool]$ok, $detail = '') { $script:results.Add(("{0}  {1}{2}" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $name, $(if ($detail) { "  ($detail)" }))); if (-not $ok) { $script:fails++ } }
function Get-Ahk($dir) { @(Get-CimInstance Win32_Process | Where-Object { $_.Name -like 'AutoHotkey*' -and $_.ExecutablePath -like "$dir\*" }) }

if (Get-Process WaggleHub.Hub -ErrorAction SilentlyContinue) { 'Close Waggle Hub first: the test copy uses the same lock and hotkeys.'; exit 2 }
if (Get-CimInstance Win32_Process | Where-Object { $_.Name -like 'AutoHotkey*' -and $_.CommandLine -match 'waggle_engine\.ahk' }) { 'A Waggle Engine is still running: close it first.'; exit 2 }

$dir = Join-Path $env:TEMP ("waggle-public-test-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Zip), $dir)
$root = (Get-ChildItem $dir -Directory | Select-Object -First 1).FullName
Check 'unpacked with no settings' (-not (Test-Path "$root\engine\settings") -and -not (Test-Path "$root\launcher.ini"))

try {
    Start-Process (Join-Path $root 'Waggle Hub.exe')
    $hub = $null; $t = Get-Date
    while (-not $hub -and ((Get-Date) - $t).TotalSeconds -lt 20) { Start-Sleep -Milliseconds 300; $hub = Get-Process WaggleHub.Hub -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1 }
    Check 'the hub window opens' ([bool]$hub)
    if (-not $hub) { throw 'no window' }
    Check 'it is the program from the test folder' ($hub.Path -like "$root\*") $hub.Path
    Check 'it is the Public Edition' ($hub.MainModule.FileVersionInfo.ProductVersion -like '*(Public)') $hub.MainModule.FileVersionInfo.ProductVersion
    $t = Get-Date; while (-not (Test-Path "$root\engine\settings\wh_config.ini") -and ((Get-Date) - $t).TotalSeconds -lt 20) { Start-Sleep -Milliseconds 300 }
    Start-Sleep 3
    Check 'the engine runs from the test folder' ((Get-Ahk $root).Count -ge 1) "$((Get-Ahk $root).Count) process(es)"
    Check 'the engine made fresh default settings' (Test-Path "$root\engine\settings\wh_config.ini")

    $win = [Windows.Automation.AutomationElement]::FromHandle($hub.MainWindowHandle)
    $all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
    $names = @($all | ForEach-Object { $_.Current.Name })
    Check 'no Waggle AI in the sidebar' (-not ($names -contains 'Waggle AI'))
    Check 'the sidebar is there' ($names -contains 'Gather' -and $names -contains 'Tools')
    # a sidebar entry: a radio button whose own name, or a text inside it, is $n
    function Select-Named($n) {
        $radios = $win.FindAll([Windows.Automation.TreeScope]::Descendants, (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::RadioButton)))
        foreach ($e in $radios) {
            $texts = @($e.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name })
            if ($e.Current.Name -eq $n -or $texts -contains $n) { $o = $null; if ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$o)) { $o.Select(); return $true } } }
        $false }
    function Invoke-ButtonWithText($text) {
        foreach ($b in $win.FindAll([Windows.Automation.TreeScope]::Descendants, (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)))) {
            $t2 = @($b.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name })
            if (($b.Current.Name -eq $text -or $t2 -contains $text) -and $b.Current.IsEnabled) { ($b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke(); return $true } }
        $false }
    # a setting saves and loads: hive slot 3 on Movement, then Save
    Check 'the Movement page opens' (Select-Named 'Movement'); Start-Sleep 1
    $picked = $false
    foreach ($e in $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)) {
        if ($e.Current.Name -eq '3' -and $e.Current.ControlType.ProgrammaticName -eq 'ControlType.RadioButton') { $o = $null; if ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$o)) { $o.Select(); $picked = $true; break } } }
    Start-Sleep 1
    $saved = $picked -and (Invoke-ButtonWithText 'Save changes')
    Start-Sleep 3
    $slot = ''; $hit = Select-String -Path "$root\engine\settings\wh_config.ini" -Pattern '^HiveSlot=(\d)' | Select-Object -First 1; if ($hit) { $slot = $hit.Matches[0].Groups[1].Value }
    Check 'a setting saves to the engine settings (hive slot 3)' ($saved -and $slot -eq '3') "HiveSlot=$slot"
    # the Motion preference: saved at once in launcher.ini
    Check 'the Settings page opens' (Select-Named 'Settings'); Start-Sleep 1
    $mot = $false
    foreach ($e in $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)) {
        if ($e.Current.Name -eq 'Reduced' -and $e.Current.ControlType.ProgrammaticName -eq 'ControlType.RadioButton') { $o = $null; if ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$o)) { $o.Select(); $mot = $true; break } } }
    Start-Sleep 1
    $m = ''; $hit = Select-String -Path "$root\launcher.ini" -Pattern '^Motion=(\w+)' -ErrorAction SilentlyContinue | Select-Object -First 1; if ($hit) { $m = $hit.Matches[0].Groups[1].Value }
    Check 'the Motion preference saves at once' ($mot -and $m -eq 'Reduced') "Motion=$m"
    # About shows versions and public links, not the planning sections
    Check 'the About page opens' (Select-Named 'About'); Start-Sleep 1
    $about = @($win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name })
    Check 'About: release notes, user guide, GitHub and bug reports' (($about -contains 'Release notes') -and ($about -contains 'User guide') -and ($about -contains 'Report a bug') -and ($about -contains 'GitHub'))
    Check 'About: no roadmap or finished work' (-not ($about -contains 'Roadmap') -and -not ($about -contains 'Finished'))

    # closing closes the engine
    [void]$hub.CloseMainWindow(); $t = Get-Date
    while ((Get-Process -Id $hub.Id -ErrorAction SilentlyContinue) -and ((Get-Date) - $t).TotalSeconds -lt 15) { Start-Sleep -Milliseconds 300 }
    Start-Sleep 2
    Check 'closing closes the hub' (-not (Get-Process -Id $hub.Id -ErrorAction SilentlyContinue))
    Check 'closing closes the engine' ((Get-Ahk $root).Count -eq 0)
    Check 'the hub wrote its log' (Test-Path "$root\automation\launcher.log")
} catch { Check "test ran to the end" $false $_.Exception.Message }
finally {
    Get-Process WaggleHub.Hub -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$root\*" } | Stop-Process -Force -ErrorAction SilentlyContinue
    Get-Ahk $root | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep 1
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
}
$results
if ($fails) { "FAILED: $fails check(s)"; exit 1 }
"PASSED: $($results.Count) checks"
exit 0
