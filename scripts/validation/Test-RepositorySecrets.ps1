# ============================================================================
#  Waggle Hub: secret scan of the Git repository, the current files and the whole history.
#  Usage:  powershell -File scripts\validation\Test-RepositorySecrets.ps1
#  Looks for Discord webhooks and bot tokens, API keys, private server links and the phone page PIN in every
#  tracked file and in every version of every file ever committed. Reports the commit, file and kind; never the
#  value. Exit 1 when anything is found. A secret found in the history must be treated as leaked even after it is
#  deleted: revoke it (delete the webhook, reset the bot token or key) and make a new one.
# ============================================================================
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $repo
$patterns = [ordered]@{
    'Discord webhook URL'        = 'discord(app)?\.com/api/webhooks/[0-9]{17,20}/[A-Za-z0-9_-]{40,}'
    'Discord bot token'          = '[MNO][A-Za-z0-9_-]{23,25}\.[A-Za-z0-9_-]{6}\.[A-Za-z0-9_-]{27,}'
    'API key or access token'    = 'sk-[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|ghp_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{40,}'
    'Roblox private server link' = 'privateServerLinkCode=[0-9]{5,}|roblox\.com/share\?code=[A-Za-z0-9]{10,}'
    'phone page PIN'             = 'RemotePin *= *[0-9]{6}'
}
$found = 0
foreach ($k in $patterns.Keys) {
    # current files
    $now = @(git grep -I -l -E $patterns[$k] -- . 2>$null | Where-Object { $_ -notlike 'scripts/validation/*' })
    foreach ($f in $now) { "FOUND [$k] in the current file $f"; $found++ }
    # every commit: the files whose content matched, per commit (git log -G looks at added or removed lines)
    $hits = @(git log --all --format='%h' -G $patterns[$k] --name-only -- . ':(exclude)scripts/validation' 2>$null | Where-Object { $_ })
    $commit = ''
    foreach ($l in $hits) {
        if ($l -match '^[0-9a-f]{7,}$') { $commit = $l; continue }
        "FOUND [$k] in the history: commit $commit, file $l"; $found++
    }
}
$commits = (git rev-list --all --count)
if ($found) { "FAILED: $found finding(s) in $commits commits. Revoke and replace any real secret listed above."; exit 1 }
"PASSED: no secrets in the current files or in any of the $commits commits."
exit 0
