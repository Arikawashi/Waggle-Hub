# ============================================================================
#  Waggle Hub: builds the Public Edition release from the Developer Edition repository.
#  Usage (from anywhere):  powershell -ExecutionPolicy Bypass -File scripts\release\Build-PublicRelease.ps1 [-AllowDirty]
#
#   1. validates the source: committed (unless -AllowDirty), engine regression checks, the hub self-test
#   2. reads the version from config\version.json and checks the release notes have a section for it
#   3. builds the hub program as the Public Edition (no self-test, no roadmap, no Waggle AI, no debug symbols)
#   4. makes a fresh releases\Public\Waggle-Hub-<version>\ (only that folder is ever deleted)
#   5. copies only the files in scripts\release\public-files.txt that Git tracks (your settings, logs, pictures and
#      backups are ignored by Git, so they can never be picked up)
#   6. ships no settings at all: the engine makes its default settings on the first start
#   7. adds the public README, release notes, user guide, licences, and builds the source zip
#      (scripts\release\source-files.txt: everything needed to rebuild the release, GPL-3.0)
#   8. anything not on the lists is left out
#   9. scans both zips' content for private files, secrets and personal details (scripts\validation)
#  10. checks every engine script in the release loads with the release's own AutoHotkey, and nothing in it
#      points at a file the release doesn't have
#  11. writes SHA256SUMS.txt (every file) and a .sha256 next to each zip
#  12. writes releases\Public\Waggle-Hub-<version>.zip and Waggle-Hub-<version>-source.zip
#
#  It never changes, moves or deletes anything outside releases\Public, and publishes nothing.
# ============================================================================
param([switch]$AllowDirty, [switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $repo
function Step($t) { "`n== $t" }
function Fail($t) { "FAILED: $t"; Remove-Item (Join-Path $env:TEMP "waggle-source-$PID") -Recurse -Force -ErrorAction SilentlyContinue; exit 1 }   # the temporary source copy goes too

# ---- 1. validate the source
Step 'Source'
$dirty = @(git status --porcelain)
if ($dirty.Count -and -not $AllowDirty) { Fail "there are $($dirty.Count) uncommitted change(s). Commit them first: the release is made from the last commit's files." }
$commit = (git rev-parse --short HEAD)
"commit $commit$(if ($dirty.Count) { " (with $($dirty.Count) uncommitted change(s): -AllowDirty)" })"

# ---- 2. version
$ver = Get-Content (Join-Path $repo 'config\version.json') -Raw | ConvertFrom-Json
if ($ver.version -notmatch '^\d+\.\d+\.\d+$') { Fail "config\version.json: version '$($ver.version)' is not like 1.2.3" }
if ($ver.channel -notin 'Stable', 'Beta') { Fail "config\version.json: a public release must be Stable or Beta, not '$($ver.channel)'" }
$name = "Waggle-Hub-$($ver.version)$(if ($ver.channel -eq 'Beta') { '-beta' })"
$notes = Get-Content (Join-Path $repo 'docs\public\RELEASE_NOTES.md') -Raw
if ($notes -notmatch "(?m)^## $([regex]::Escape($ver.label))\s*$") { Fail "docs\public\RELEASE_NOTES.md has no '## $($ver.label)' section" }
"Waggle Hub $($ver.version), engine $($ver.engineVersion), $($ver.channel): $name"

if (-not $SkipTests) {
    Step 'Tests'
    $t = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'engine\tests\Test-Engine.ps1') -SkipHubSelfTest 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) { $t; Fail 'engine regression checks' }
    ($t -split "`n" | Where-Object { $_ -match 'passed' }) -join ''
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'hub\build.ps1') -NoInstall | Out-Null
    if ($LASTEXITCODE -ne 0) { Fail 'the Developer Edition did not build' }
    $st = Join-Path $env:TEMP "waggle-release-selftest-$PID"
    $p = Start-Process (Join-Path $repo 'hub\bin\WaggleHub.Hub.exe') -ArgumentList "--selftest `"$st`"" -PassThru -Wait
    $lines = @(Get-Content (Join-Path $st 'selftest.txt') -ErrorAction SilentlyContinue)
    Remove-Item $st -Recurse -Force -ErrorAction SilentlyContinue
    if ($p.ExitCode -ne 0 -or $lines -notcontains 'PASSED') { $lines | Where-Object { $_ -like 'FAIL*' }; Fail 'hub self-test' }
    "hub self-test: $(@($lines | Where-Object { $_ -like 'ok *' }).Count) checks passed"
}

# ---- 3. the Public Edition of the hub program
Step 'Public Edition build'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'hub\build.ps1') -Edition Public
if ($LASTEXITCODE -ne 0) { Fail 'the Public Edition did not build' }
$pubBin = Join-Path $repo 'hub\bin\Public'

# ---- 4. a fresh release folder (only inside releases\Public)
$outRoot = Join-Path $repo 'releases\Public'
$out = Join-Path $outRoot $name
if (-not $out.StartsWith($outRoot + '\')) { Fail 'release folder outside releases\Public' }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
foreach ($z in "$out.zip", "$out-source.zip", "$out.zip.sha256", "$out-source.zip.sha256") { if (Test-Path $z) { Remove-Item $z -Force } }
New-Item -ItemType Directory -Force $out | Out-Null

# ---- 5-8. copy the allowed tracked files
function Get-Allowed([string]$list) {
    $pats = @(Get-Content (Join-Path $PSScriptRoot $list) | Where-Object { $_ -and $_ -notmatch '^\s*#' } | ForEach-Object { $_.Trim() })
    $tracked = @(git -c core.quotepath=off ls-files)
    $tracked | Where-Object { $f = $_; @($pats | Where-Object { $f -like $_ }).Count -gt 0 }
}
Step 'Player files'
$files = @(Get-Allowed 'public-files.txt')
foreach ($f in $files) {
    $dst = Join-Path $out ($f -replace '/', '\')
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo $f) $dst
}
New-Item -ItemType Directory -Force (Join-Path $out 'app') | Out-Null
foreach ($f in 'WaggleHub.Hub.exe', 'WaggleHub.Hub.exe.config') { Copy-Item (Join-Path $pubBin $f) (Join-Path $out "app\$f") }
Copy-Item (Join-Path $repo 'docs\public\README.md') (Join-Path $out 'README.md')
"$($files.Count + 3) files"

# the source set, in its own folder, zipped separately
Step 'Source files'
$srcName = "$name-source"
$src = Join-Path $env:TEMP "waggle-source-$PID\$srcName"
New-Item -ItemType Directory -Force $src | Out-Null
$sfiles = @(Get-Allowed 'source-files.txt')
foreach ($f in $sfiles) {
    $dst = Join-Path $src ($f -replace '/', '\')
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo $f) $dst
}
Copy-Item (Join-Path $repo 'docs\public\README.md') (Join-Path $src 'README.md')
"$($sfiles.Count + 1) files"

# ---- 9. safety scan
Step 'Safety scan'
foreach ($d in $out, $src) {
    $r = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'scripts\validation\Test-ReleaseSafety.ps1') -Path $d -Quiet 2>&1
    $r
    if ($LASTEXITCODE -ne 0) { Fail "safety scan of $(Split-Path $d -Leaf)" }
}

# ---- 10. the release stands on its own
Step 'Release checks'
$ahk = Join-Path $out 'engine\runtime\AutoHotkey32.exe'
$scripts = @(Get-ChildItem (Join-Path $out 'engine') -Recurse -Filter *.ahk | Where-Object { $_.DirectoryName -match '\\engine\\(core|services|tools)$' -and $_.Name -notin 'planters.ahk', 'reconnect.ahk', 'quests.ahk', 'gathering.ahk', 'walking.ahk', 'night.ahk', 'WaggleReport.ahk', 'WaggleBuffs.ahk' })   # parts loaded by other scripts
foreach ($s in $scripts) {
    $si = New-Object System.Diagnostics.ProcessStartInfo $ahk
    $si.Arguments = "/ErrorStdOut /validate `"$($s.FullName)`""; $si.UseShellExecute = $false; $si.CreateNoWindow = $true; $si.RedirectStandardError = $true
    $p = [System.Diagnostics.Process]::Start($si); $err = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit(30000)) { $p.Kill(); Fail "$($s.Name) did not load in 30 s" }
    if ($p.ExitCode -ne 0) { Fail "$($s.Name) does not load in the release: $($err.Result -replace '\s+', ' ')" }
}
"all $($scripts.Count) engine scripts load from the release (every #Include found)"
$need = @('Waggle Hub.exe', 'app\WaggleHub.Hub.exe', 'engine\core\waggle_engine.ahk', 'engine\runtime\AutoHotkey32.exe', 'LICENSE', 'engine\LICENSE.md', 'THIRD_PARTY_NOTICES.md', 'docs\developer\WAGGLE_CHANGES.md', 'docs\public\RELEASE_NOTES.md', 'docs\public\USER_GUIDE.md', 'README.md')
$gone = @($need | Where-Object { -not (Test-Path (Join-Path $out $_)) })
if ($gone) { Fail "missing in the release: $($gone -join ', ')" }
foreach ($f in 'tools\Calibrate.ahk', 'tools\PictureCheck.ahk', 'tools\PathRecorder.ahk') { if (-not (Test-Path (Join-Path $out "engine\$f"))) { Fail "the hub's Tools page needs engine\$f" } }
if (Test-Path (Join-Path $out 'engine\settings')) { Fail 'engine\settings must not ship' }
foreach ($m in [regex]::Matches((Get-Content (Join-Path $out 'README.md') -Raw), '\]\(([^)#\s:]+)\)')) {
    if (-not (Test-Path (Join-Path $out ($m.Groups[1].Value -replace '/', '\')))) { Fail "README.md links to $($m.Groups[1].Value), which the release doesn't have" } }
'required files, licences and the tools the hub opens are present; no settings ship'

# ---- 11-12. checksums and zips
Step 'Checksums and zips'
$sums = Get-ChildItem $out -Recurse -File | Sort-Object FullName | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.FullName.Substring($out.Length + 1).Replace('\', '/') }
[IO.File]::WriteAllLines((Join-Path $out 'SHA256SUMS.txt'), $sums, (New-Object Text.UTF8Encoding($false)))
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($out, "$out.zip", 'Optimal', $true)
[IO.Compression.ZipFile]::CreateFromDirectory($src, "$out-source.zip", 'Optimal', $true)
Remove-Item (Split-Path $src) -Recurse -Force
foreach ($z in "$out.zip", "$out-source.zip") {
    $h = (Get-FileHash $z -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$z.sha256", "$h  $(Split-Path $z -Leaf)`n")
    # the zips themselves are scanned once more
    $r = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'scripts\validation\Test-ReleaseSafety.ps1') -Path $z -Quiet 2>&1
    if ($LASTEXITCODE -ne 0) { $r; Fail "safety scan of $(Split-Path $z -Leaf)" }
    '{0}  {1:N1} MB  sha256 {2}' -f (Split-Path $z -Leaf), ((Get-Item $z).Length / 1MB), $h
}
"`nRELEASE READY (not published): $outRoot"
exit 0
