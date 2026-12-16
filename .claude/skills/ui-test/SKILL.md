---
name: ui-test
description: Use after changing drawing, overlay placement or the settings window, to check the result on screen.
---

# UI test

1. The script needs the desktop and no running copy (ask the user before stopping theirs).
2. Run `.\tools\ui-test.ps1`. It builds a dev copy, uses throwaway settings, opens every settings tab and fails
   if a process exits or an error is logged.
3. **Look at the screenshots** it lists: `taskbar.png` and `tab-*.png`. Passing only means nothing crashed.
4. Screenshots contain the whole taskbar. Don't commit them without checking what is visible.

Not covered, check by hand when relevant: hover, right-click menu, secondary monitors, floating mode over a
fullscreen app, auto-hide taskbar, Explorer restart (`Stop-Process -Name explorer`, only with permission).

To try a specific setting, put a partial `settings.json` in a folder and point `TASKBARMONITORLITE_HOME` at it,
for example `{ "Theme": "Light", "Counters": [ { "Id": "DISK", "Layout": "Stacked" } ] }`.
