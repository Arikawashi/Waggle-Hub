# ============================================================================
#  Waggle Hub: start-up, memory and page-switch measurements of a release, in isolation.
#  Usage:  powershell -File scripts\validation\Measure-Hub.ps1 -Zip releases\Public\Waggle-Hub-<version>.zip [-Runs 5] [-Out file.csv]
#  Unpacks the zip into an empty temporary folder (fresh default settings, nothing shared with your own copy) and,
#  per run: starts "Waggle Hub.exe", times until the hub window is shown, reads memory and CPU 20 s later (and the engine's idle CPU over 15 s), opens
#  every sidebar page once (timing each until its title is on screen), reads memory again, and closes the hub
#  (which closes the engine). The macro is never started. Refuses while any Waggle Hub is open.
#  Numbers depend on this PC and what else runs; compare runs made the same way on the same PC only.
# ============================================================================
param([Parameter(Mandatory)][string]$Zip, [int]$Runs = 5, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.IO.Compression.FileSystem
if (Get-Process WaggleHub.Hub -ErrorAction SilentlyContinue) { throw 'Close Waggle Hub first (both copies use the same lock and hotkeys).' }

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("waggle-measure-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Zip).Path, $tmp)
$root = (Get-ChildItem $tmp -Recurse -Filter 'Waggle Hub.exe' | Select-Object -First 1).DirectoryName
$A = [Windows.Automation.AutomationElement]
$rows = New-Object System.Collections.Generic.List[object]
try {
    for ($run = 1; $run -le $Runs; $run++) {
        $sw = [Diagnostics.Stopwatch]::StartNew()
        Start-Process (Join-Path $root 'Waggle Hub.exe') -WorkingDirectory $root
        $hub = $null
        while ($sw.Elapsed.TotalSeconds -lt 30) {
            $hub = Get-Process WaggleHub.Hub -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$root*" } | Select-Object -First 1
            if ($hub) { $hub.Refresh(); if ($hub.MainWindowHandle -ne 0) { $win = $A::FromHandle($hub.MainWindowHandle); if (-not $win.Current.IsOffscreen -and $win.Current.BoundingRectangle.Width -gt 0) { break } } }
            Start-Sleep -Milliseconds 10
        }
        $shown = $sw.Elapsed.TotalSeconds
        # the engine and its helper scripts (AutoHotkey) while the macro is stopped: CPU used during the 15 s below
        function Get-Ahk { @(Get-Process AutoHotkey32, AutoHotkey64 -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$root*" }) }
        Start-Sleep -Seconds 5; $ahk0 = @{}; foreach ($ap in Get-Ahk) { $ahk0[$ap.Id] = $ap.TotalProcessorTime.TotalSeconds }
        Start-Sleep -Seconds 15; $hub.Refresh()
        $ahk = Get-Ahk; $ahkCpu = 0; foreach ($ap in $ahk) { $ap.Refresh(); $ahkCpu += $ap.TotalProcessorTime.TotalSeconds - $(if ($ahk0.ContainsKey($ap.Id)) { $ahk0[$ap.Id] } else { 0 }) }
        $ws15 = $hub.WorkingSet64 / 1MB; $pv15 = $hub.PrivateMemorySize64 / 1MB; $cpu15 = $hub.TotalProcessorTime.TotalSeconds; $thr = $hub.Threads.Count

        # every sidebar page once: time from selecting it until its page title is on screen
        $win = $A::FromHandle($hub.MainWindowHandle); $wr = $win.Current.BoundingRectangle
        $pages = @(foreach ($e in $win.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition($A::ControlTypeProperty, [Windows.Automation.ControlType]::RadioButton)))) {
            $b = $e.Current.BoundingRectangle; if ($b.Left -lt $wr.Left + 260 -and $b.Width -gt 60) { $t = $e.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($A::ControlTypeProperty, [Windows.Automation.ControlType]::Text))); @{ E = $e; Name = $(if ($e.Current.Name) { $e.Current.Name } else { $t.Current.Name }) } } })
        $switch = @()
        foreach ($pg in ($pages | Select-Object -Skip 1) + $pages[0]) {
            $t0 = [Diagnostics.Stopwatch]::StartNew()
            ($pg.E.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)).Select()
            $cond = New-Object Windows.Automation.AndCondition((New-Object Windows.Automation.PropertyCondition($A::ControlTypeProperty, [Windows.Automation.ControlType]::Text)), (New-Object Windows.Automation.PropertyCondition($A::NameProperty, $pg.Name)))
            while ($t0.ElapsedMilliseconds -lt 5000) {
                $hits = @($win.FindAll('Descendants', $cond) | Where-Object { $_.Current.BoundingRectangle.Left -gt $wr.Left + 180 -and -not $_.Current.IsOffscreen })
                if ($hits) { break }; Start-Sleep -Milliseconds 5 }
            $switch += $t0.Elapsed.TotalMilliseconds
        }
        Start-Sleep -Seconds 3; $hub.Refresh()
        $row = [pscustomobject]@{
            Run = $run; StartupSeconds = [math]::Round($shown, 2)
            WorkingSet15sMB = [math]::Round($ws15); Private15sMB = [math]::Round($pv15); Cpu15sSeconds = [math]::Round($cpu15, 2); Threads = $thr
            EngineProcesses = $ahk.Count; EngineCpuIdle15sSeconds = [math]::Round($ahkCpu, 2); EngineWorkingSetMB = [math]::Round((($ahk | Measure-Object WorkingSet64 -Sum).Sum) / 1MB)
            PagesOpened = $pages.Count; PageSwitchAvgMs = [math]::Round(($switch | Measure-Object -Average).Average); PageSwitchMaxMs = [math]::Round(($switch | Measure-Object -Maximum).Maximum)
            WorkingSetAllPagesMB = [math]::Round($hub.WorkingSet64 / 1MB); PrivateAllPagesMB = [math]::Round($hub.PrivateMemorySize64 / 1MB)
        }
        $rows.Add($row); $row | Format-List | Out-String | Write-Host
        [void]$hub.CloseMainWindow(); [void]$hub.WaitForExit(20000); Start-Sleep -Seconds 4
        Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$root*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    }
} finally {
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$tmp*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Seconds 1; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($Out) { $rows | Export-Csv $Out -NoTypeInformation }
"runs: $($rows.Count)  start-up {0:0.00}-{1:0.00} s  working set 15 s {2}-{3} MB  private 15 s {4}-{5} MB  page switch avg {6}-{7} ms  after all pages {8}-{9} MB working set" -f `
    ($rows.StartupSeconds | Measure-Object -Minimum).Minimum, ($rows.StartupSeconds | Measure-Object -Maximum).Maximum,
    ($rows.WorkingSet15sMB | Measure-Object -Minimum).Minimum, ($rows.WorkingSet15sMB | Measure-Object -Maximum).Maximum,
    ($rows.Private15sMB | Measure-Object -Minimum).Minimum, ($rows.Private15sMB | Measure-Object -Maximum).Maximum,
    ($rows.PageSwitchAvgMs | Measure-Object -Minimum).Minimum, ($rows.PageSwitchAvgMs | Measure-Object -Maximum).Maximum,
    ($rows.WorkingSetAllPagesMB | Measure-Object -Minimum).Minimum, ($rows.WorkingSetAllPagesMB | Measure-Object -Maximum).Maximum
