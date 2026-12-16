# Release description: the version's section of CHANGELOG.md plus how to install. Fails if the section is missing.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$changelog = Get-Content (Join-Path (Split-Path $PSScriptRoot) 'CHANGELOG.md') -Raw -Encoding utf8
$section = [regex]::Match($changelog, "(?ms)^## $([regex]::Escape($Version)) [^\n]*\n(.*?)(?=^## |\z)")
if (-not $section.Success) { throw "CHANGELOG.md has no '## $Version - <date>' section" }

$section.Groups[1].Value.Trim()
@"

## Install

Download and run ``TaskbarMonitorLite-$Version-setup.exe``. It installs for the current user, no admin rights
needed. Needs Windows 11 and the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).

The setup program is not code-signed, so SmartScreen may warn: "More info" > "Run anyway".
"@
