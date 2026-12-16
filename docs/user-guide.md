# User guide

## Install

Requirements: Windows 11, PowerShell 7, .NET 10 Desktop Runtime.

```powershell
git clone https://github.com/denymen/taskbar-monitor-lite
cd taskbar-monitor-lite
.\build.ps1
dotnet bin\TaskbarMonitorLite.dll
```

Keep the folder where it is: autostart points at the DLL inside it.

## Use

| Action | Result |
| --- | --- |
| Hover a graph | highlights it and shows details and hover-only labels |
| Left click a graph | Task Manager |
| Right click a graph or the tray icon | menu: Settings, Task Manager, Resource Monitor, About, Exit |
| Double click the tray icon | Settings |

In **Settings**, changes are saved and applied immediately. "Undo changes made since this window opened" is on
the General tab.

## Start with Windows

Settings > General > **Start with Windows**. This adds `taskbar-monitor-lite` to
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, starting without a console window.

## Update

Exit from the tray menu, then:

```powershell
git pull
.\build.ps1
```

## Uninstall

Turn off "Start with Windows", choose Exit, delete the folder and `%LOCALAPPDATA%\TaskbarMonitorLite`.
