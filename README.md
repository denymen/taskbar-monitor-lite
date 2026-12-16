# Taskbar Monitor Lite

CPU, memory, disk, network, GPU and GPU memory graphs on the Windows 11 taskbar.

A from-scratch .NET 10 rewrite inspired by
[leandrosa81/taskbar-monitor](https://github.com/leandrosa81/taskbar-monitor), with a lighter sampling and
drawing path. Licensed under GPL-3.0, like the original.

## Build and run

Needs Windows 11, PowerShell 7 and the .NET 10 Desktop Runtime. No SDK: `build.ps1` uses the C# compiler
that ships with PowerShell.

```powershell
.\build.ps1
```

```powershell
dotnet bin\TaskbarMonitorLite.dll
```

`dotnet` keeps a console window open when started this way. The "start with Windows" option in the settings
window launches it headless.

## Features

- Embedded in the taskbar, or floating above it.
- Settings window (Hungarian UI) with live preview, changes applied immediately: graph style (area, line, bars,
  gauge) and layout (single, stacked, mirrored; per-core CPU), title and value visibility, position and shadow,
  fonts and colours, sizes, order, per-monitor side and offset. A "classic" preset takes over the original's theme.
- Right-click menu (settings, Task Manager, Resource Monitor, about) on the graphs and the tray icon; left click
  opens Task Manager.
- Settings are stored in `%LOCALAPPDATA%\TaskbarMonitorLite\settings.json`. On first start the basics are
  imported from the original program's config, if present (which is never modified).

## Status

Early. Tried on the primary monitor of one machine. Not yet verified: hover and right-click menu, secondary
monitors, fullscreen hiding in floating mode, auto-hide taskbar, Explorer restart, long runs.
Vertical taskbars and Windows 10 are not supported. The UI is Hungarian only.
