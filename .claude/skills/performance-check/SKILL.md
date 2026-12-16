---
name: performance-check
description: Use after changing sampling, drawing, timers or hooks, or when someone reports CPU or memory use.
---

# Performance check

1. Start the monitor, wait 30 s for startup to settle.
2. Measure 60 s:
   ```powershell
   $id = (Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object { $_.CommandLine -match 'TaskbarMonitorLite' -and $_.CommandLine -notmatch '--settings' }).ProcessId
   $a = (Get-Process -Id $id).CPU; Start-Sleep 60; $p = Get-Process -Id $id
   '{0:N2}% of one core, {1:N0} MB private' -f (($p.CPU - $a) / 60 * 100), ($p.PrivateMemorySize64 / 1MB)
   ```
3. Compare before and after the change in the same session; system load moves the numbers a lot.
4. Budget and past figures: `docs/performance.md`. Above 1% of one core at a 1 s interval needs an explanation.
5. Report what you measured, including the settings used. Never quote an old figure as current.
