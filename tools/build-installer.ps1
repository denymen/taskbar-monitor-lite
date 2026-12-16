# Builds the DLL and packs it into dist\TaskbarMonitorLite-<version>-setup.exe. Needs Inno Setup 6.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dist = Join-Path $root 'dist'

$iscc = "$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup)' }

& "$root\build.ps1" -OutDir "$dist\bin"
$version = [Reflection.AssemblyName]::GetAssemblyName("$dist\bin\TaskbarMonitorLite.dll").Version.ToString(3)

& $iscc /Q "/DAppVersion=$version" "/DBinDir=$dist\bin" "/O$dist" "$root\installer\setup.iss"
if ($LASTEXITCODE) { throw "ISCC failed with exit code $LASTEXITCODE" }
"Built $dist\TaskbarMonitorLite-$version-setup.exe"
