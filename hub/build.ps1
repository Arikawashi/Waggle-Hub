# Builds Waggle Hub (the hub window) with the .NET 10 SDK; it runs on .NET Framework 4.8, which is part of Windows.
#   hub\build.ps1                    Developer Edition -> app\WaggleHub.Hub.exe (what "Waggle Hub.exe" starts here)
#   hub\build.ps1 -Edition Public    Public Edition    -> hub\bin\Public\ (the release builder takes it from there;
#                                    no self-test or test switches, no roadmap, no debug symbols, deterministic)
# The version comes from config\version.json.
param([ValidateSet('Developer', 'Public')][string]$Edition = 'Developer', [switch]$NoInstall)   # -NoInstall: leave app\ alone (the release builder uses it)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'   # no usage data sent to Microsoft from builds
$env:DOTNET_NOLOGO = '1'
dotnet build (Join-Path $PSScriptRoot 'WaggleHub.Hub.csproj') -c Release --nologo -v q "-p:Edition=$Edition"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($Edition -eq 'Developer' -and $NoInstall) { "Built $(Join-Path $PSScriptRoot 'bin\WaggleHub.Hub.exe') (Developer Edition, not copied to app)"; exit 0 }
if ($Edition -eq 'Public') { "Built $(Join-Path $PSScriptRoot 'bin\Public\WaggleHub.Hub.exe') (Public Edition)"; exit 0 }
$app = Join-Path (Split-Path $PSScriptRoot -Parent) 'app'
New-Item -ItemType Directory -Force $app | Out-Null
foreach ($f in 'WaggleHub.Hub.exe', 'WaggleHub.Hub.exe.config') { Copy-Item (Join-Path $PSScriptRoot "bin\$f") (Join-Path $app $f) -Force }
"Built $app\WaggleHub.Hub.exe (Developer Edition)"
