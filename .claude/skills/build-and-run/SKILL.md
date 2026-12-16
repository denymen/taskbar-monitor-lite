---
name: build-and-run
description: Use when building Taskbar Monitor Lite, starting or restarting it, or when the build fails.
---

# Build and run

1. Check for a running copy; it locks `bin\`:
   ```powershell
   Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object CommandLine -match 'TaskbarMonitorLite' | Select-Object ProcessId, CommandLine
   ```
2. Either build elsewhere (leaves the running copy alone):
   ```powershell
   .\build.ps1 -OutDir "$env:TEMP\tbml-dev"
   ```
   or, if the user agrees to a restart, `Stop-Process -Id <pid>` and then `.\build.ps1`.
3. Start it without a console window (from the repository root, in the user's own terminal):
   ```powershell
   Start-Process conhost.exe -ArgumentList "--headless `"C:\Program Files\dotnet\dotnet.exe`" `"$PWD\bin\TaskbarMonitorLite.dll`""
   ```
4. Errors at run time are appended to `%TEMP%\taskbar-monitor-lite.log`.

| Symptom | Cause |
| --- | --- |
| "Cannot bind argument to parameter 'Path'" near `$version` | .NET 10 Desktop Runtime missing |
| `Add-Type` fails on `Microsoft.CodeAnalysis` | not PowerShell 7 (`pwsh`) |
| Cannot write the DLL | a copy is running |
| Starts and exits at once | another instance holds the mutex |
