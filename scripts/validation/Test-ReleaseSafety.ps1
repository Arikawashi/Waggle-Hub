# ============================================================================
#  Waggle Hub: release safety scan. Fails (exit 1) when a public release folder or zip holds anything private.
#  Usage:  powershell -File scripts\validation\Test-ReleaseSafety.ps1 -Path <release folder or .zip>
#  Checks every file name against the files that must never ship (roadmap, development changelog, settings,
#  logs, debug pictures, backups, tests, development tools, debug symbols, unreleased Waggle AI) and every file's
#  content, text and programs alike (read as plain and as UTF-16 text), for: Discord webhooks and bot tokens,
#  API keys, Roblox private-server links, the phone page PIN, e-mail addresses, this PC's user folder and user name.
#  It reports the file, the kind and the line, never the value it found.
# ============================================================================
param([Parameter(Mandatory)][string]$Path, [switch]$Quiet)
$ErrorActionPreference = 'Stop'

$work = $Path
$tempDir = $null
if ($Path -like '*.zip') {
    $tempDir = Join-Path $env:TEMP ("waggle-scan-" + [guid]::NewGuid().ToString('N'))
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Path), $tempDir)
    $work = $tempDir
}
$root = (Resolve-Path $work).Path.TrimEnd('\')
$findings = New-Object System.Collections.Generic.List[object]
function Add-Finding($file, $kind, $where) { $findings.Add([pscustomobject]@{ File = $file; Kind = $kind; Where = $where }) }

# ---- files that must never be in a public release (paths use / here)
$forbidden = [ordered]@{
    'internal roadmap or finished-work list'  = '(^|/)(ROADMAP|DONE)\.md$'
    'development changelog or private docs'    = '(^|/)(DEVELOPMENT_CHANGELOG|RELEASING)\.md$|(^|/)docs/private/'
    'personal settings file'                   = '(^|/)(wh_config|nm_config|launcher|manual_planters|walkback_stats|waggle_state|field_config)\.ini$'
    'player data (settings folder)'            = '(^|/)engine/settings/.'
    'honey history or session statistics'      = 'honey_history\.csv$|(^|/)benchmarks/'
    'log file'                                 = '\.log$'
    # (assets\images\calibrated holds the game pictures Waggle re-captured and ships, like the quest words; a player's own
    #  calibrations land there too, but releases copy only Git-tracked files, so those can never be included)
    'debug pictures or picture-check output'   = '(^|/)(debug_shots|picturecheck)/'
    'backup'                                   = '\.(bak|old)$|(^|/)backups?/'
    'profiles'                                 = '(^|/)profiles/'
    'tests or development tools'               = '(^|/)(tests|development|diagnostics)/'
    'debug symbols or build output'            = '\.pdb$|(^|/)(obj|bin)/'
    'unreleased Waggle AI'                     = '(^|/)engine/ai/|PageAI\.ps1$'
    'classic development hub'                  = '(^|/)WaggleHub\.ps1$|(^|/)ui/Page'
    'Git data'                                 = '(^|/)\.git/'
    'shortcut pointing at this PC'             = '\.lnk$'
}
# ---- content that must never be in a public release (patterns only; values are never printed)
$user = [regex]::Escape($env:USERNAME)
$secrets = [ordered]@{
    'Discord webhook URL'        = 'discord(?:app)?\.com/api/webhooks/\d{17,20}/[\w-]{40,}'
    'Discord bot token'          = '(?<![\w-])[MNO][\w-]{23,25}\.[\w-]{6}\.[\w-]{27,}(?![\w-])'
    # (word edges, so a run of letters inside stored picture data, which is base64 text, doesn't count)
    'API key or access token'    = '(?<![A-Za-z0-9+/_-])(?:sk-[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|ghp_[A-Za-z0-9]{36}|github_pat_\w{40,}|xox[bp]-[\w-]{20,})(?![A-Za-z0-9+/=_-])'
    'Roblox private server link' = 'privateServerLinkCode=\d{5,}|roblox\.com/share\?code=\w{10,}'
    'phone page PIN'             = 'RemotePin\s*=\s*\d{6}'
    'this PC''s user folder'     = "[A-Za-z]:\\{1,2}Users\\{1,2}$user(?![\w])|/Users/$user(?![\w])"
    'this PC''s user name'       = "(?<![\w])$user(?![\w])"
    'e-mail address'             = '(?<![\w.+-])[\w.+-]+@(?:[A-Za-z0-9-]+\.)+[A-Za-z]{2,}(?![\w.-])'
}
# public e-mail addresses that belong in the files (licences, credits of third-party code)
$allowedEmails = @('noreply@anthropic.com')
$latin = [Text.Encoding]::GetEncoding(28591)

$files = @(Get-ChildItem $root -Recurse -File -Force)
foreach ($f in $files) {
    $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/')
    foreach ($k in $forbidden.Keys) { if ($rel -match $forbidden[$k]) { Add-Finding $rel $k 'file name' } }
    if ($f.Length -gt 64MB) { Add-Finding $rel 'file too large to scan' "$([int]($f.Length / 1MB)) MB"; continue }
    $bytes = [IO.File]::ReadAllBytes($f.FullName)
    $isText = $f.Extension -match '^\.(ahk|ps1|cs|xaml|md|txt|ini|json|csproj|manifest|config|vbs|bat|xml|csv|html?)$' -or $f.Name -in 'LICENSE', '.gitignore', '.gitattributes'
    $views = @(@{ Name = 'text'; Text = $latin.GetString($bytes) })
    if (-not $isText) { $views += @{ Name = 'UTF-16 text'; Text = [Text.Encoding]::Unicode.GetString($bytes) } }
    foreach ($v in $views) {
        foreach ($k in $secrets.Keys) {
            foreach ($m in [regex]::Matches($v.Text, $secrets[$k], 'IgnoreCase')) {
                if ($k -eq 'e-mail address' -and $allowedEmails -contains $m.Value.ToLowerInvariant()) { continue }
                # GitHub's privacy addresses (name@users.noreply.github.com) are public on purpose and hide the real one
                if ($k -eq 'e-mail address' -and $m.Value -like '*@users.noreply.github.com') { continue }
                # in programs and other binary files (third-party runtimes, window themes) addresses are their authors' credits
                if ($k -eq 'e-mail address' -and -not $isText) { continue }
                $where = if ($isText) { 'line ' + (($v.Text.Substring(0, $m.Index) -split "`n").Count) } else { "$($v.Name) at byte $($m.Index)" }
                Add-Finding $rel $k $where
            }
        }
    }
}
if ($tempDir) { Remove-Item $tempDir -Recurse -Force -ErrorAction SilentlyContinue }

if (-not $Quiet) { "Scanned $($files.Count) files in $Path" }
if ($findings.Count) {
    "FAILED: $($findings.Count) finding(s). Values are not shown; open the file at the place given to see it."
    $findings | Sort-Object File, Kind | ForEach-Object { "  $($_.File)  [$($_.Kind)]  $($_.Where)" } | Select-Object -First 200
    exit 1
}
'PASSED: no private files, secrets or personal details found.'
exit 0
