# Builds "Waggle Hub.exe" (the app launcher) with the C# compiler that ships with Windows.
# Run from anywhere:  powershell -ExecutionPolicy Bypass -File launcher\build.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'The .NET Framework 4 C# compiler (csc.exe) was not found.' }
$out = Join-Path $root 'Waggle Hub.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    "/win32icon:$(Join-Path $root 'assets\icon.ico')" `
    /reference:System.Windows.Forms.dll `
    "/out:$out" (Join-Path $PSScriptRoot 'WaggleHubLauncher.cs')
if ($LASTEXITCODE -ne 0) { throw "Build failed (csc exit $LASTEXITCODE)" }
"Built $out"
