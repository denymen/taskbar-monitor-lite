# User guide

## Install

Requirements: Windows 11 and the .NET 10 Desktop Runtime (x64).

Download the setup program from the
[latest release](https://github.com/denymen/taskbar-monitor-lite/releases/latest) and run it. It installs for
the current user into `%LOCALAPPDATA%\Programs\TaskbarMonitorLite`. It is not code-signed, so SmartScreen may
warn: "More info" > "Run anyway".

### From source

Also needs PowerShell 7.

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

Settings > About > **Check for updates**; when there is a newer release, **Download and install** downloads its setup
program, checks it against the SHA-256 GitHub reports, runs it silently and starts the monitor again, which then shows a notification. The settings
window closes.

**Install updates automatically** (off by default) does the same without asking: the monitor checks a few minutes
after it starts and then once a day, and waits while the settings window is open. A version whose setup failed is not
tried again automatically; errors go to `%TEMP%\taskbar-monitor-lite.log`. The setup program is not code-signed, so
with this on, whatever is released on GitHub gets installed.

Only an installed copy updates itself. By hand: exit from the tray menu, then run the newer setup program. From source:

```powershell
git pull
.\build.ps1
```

## Uninstall

Choose Exit, then uninstall from Windows Settings > Apps. Settings stay in `%LOCALAPPDATA%\TaskbarMonitorLite`;
delete that folder too if you do not want them. From source: turn off "Start with Windows", choose Exit and
delete both folders.
