# ============================================================================
#  Waggle Hub: prepares the public repository (Waggle-Hub) as a separate local Git repository with its own history.
#  Usage:  powershell -File scripts\release\Export-PublicRepository.ps1
#  Builds releases\Public\Waggle-Hub-repository\ from scripts\release\source-files.txt (Git-tracked files only), with
#  docs\public\README.md as its README, scans it (scripts\validation\Test-ReleaseSafety.ps1), and commits it as one new
#  commit in a NEW repository: none of the private repository's history, branches or tags come along.
#  Run it again for each release: it adds a commit to that repository (its earlier public history is kept).
#  It adds no remote and pushes nothing. Publishing is yours to do after you have looked at the files:
#    cd releases\Public\Waggle-Hub-repository
#    git remote add origin https://github.com/Arikawashi/Waggle-Hub.git
#    git push -u origin main
# ============================================================================
param([string]$AuthorName = 'Arikawashi', [string]$AuthorEmail = 'Arikawashi@users.noreply.github.com')
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $repo
$ver = Get-Content (Join-Path $repo 'config\version.json') -Raw | ConvertFrom-Json
$out = Join-Path $repo 'releases\Public\Waggle-Hub-repository'
if (-not $out.StartsWith((Join-Path $repo 'releases\Public') + '\')) { throw 'export folder outside releases\Public' }

# keep the public repository's own .git; replace every other file with the current source set
if (Test-Path $out) { Get-ChildItem $out -Force | Where-Object { $_.Name -ne '.git' } | Remove-Item -Recurse -Force }
else { New-Item -ItemType Directory -Force $out | Out-Null }
$pats = @(Get-Content (Join-Path $PSScriptRoot 'source-files.txt') | Where-Object { $_ -and $_ -notmatch '^\s*#' } | ForEach-Object { $_.Trim() })
$files = @(git -c core.quotepath=off ls-files | Where-Object { $f = $_; @($pats | Where-Object { $f -like $_ }).Count -gt 0 })
foreach ($f in $files) {
    $dst = Join-Path $out ($f -replace '/', '\')
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo $f) $dst
}
Copy-Item (Join-Path $repo 'docs\public\README.md') (Join-Path $out 'README.md') -Force
"$($files.Count + 1) files in $out"

# scan before committing (the .git folder is not scanned: it is about to hold only these files)
$tmpScan = Join-Path $env:TEMP "waggle-repo-scan-$PID"
robocopy $out $tmpScan /E /XD .git /NFL /NDL /NJH /NJS /NP | Out-Null
$r = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'scripts\validation\Test-ReleaseSafety.ps1') -Path $tmpScan -Quiet
$code = $LASTEXITCODE
Remove-Item $tmpScan -Recurse -Force
$r
if ($code -ne 0) { 'Not committed: fix the findings first.'; exit 1 }

Push-Location $out
try {
    if (-not (Test-Path '.git')) { git init -q -b main; 'new repository (no remote)' }
    git config user.name $AuthorName
    git config user.email $AuthorEmail
    git add -A
    if (git status --porcelain) {
        git commit -q -m "Waggle Hub $($ver.label)" -m "Public source of Waggle Hub $($ver.version) and Waggle Engine $($ver.engineVersion) ($($ver.channel))."
        git tag -f "v$($ver.version)$(if ($ver.channel -eq 'Beta') { '-beta' })" | Out-Null
        "committed: $(git log --oneline -1)"
    } else { 'nothing changed since the last export' }
    "remotes: $(@(git remote).Count) (nothing is pushed)"
} finally { Pop-Location }
