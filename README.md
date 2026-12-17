<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo/logo-on-dark.svg">
  <img alt="" src="assets/logo/logo-on-light.svg" width="420">
</picture>

# Taskbar Monitor Lite

CPU, memory, disk, network, GPU and GPU memory graphs on the Windows 11 taskbar.

A from-scratch .NET 10 rewrite inspired by
[leandrosa81/taskbar-monitor](https://github.com/leandrosa81/taskbar-monitor), with a lighter sampling and
drawing path. In a one-minute measurement on one laptop it used 0.31% of one core
([details](docs/performance.md)).

<p align="center">
  <img src="docs/images/taskbar.png" alt="CPU, memory, disk, network, GPU and GPU memory graphs on the Windows 11 taskbar" width="442">
</p>

### Looks and graph styles

Everything below is on the real taskbar. The looks are presets on the Appearance tab, or set per monitor on the
Monitors tab; the graph style and layout are chosen per graph on the Graphs tab.

| | |
| --- | --- |
| **Modern**, area graphs (default) | <img src="docs/images/style-modern-area.png" alt="Modern look, area graphs" width="412"> |
| **Modern**, line graphs | <img src="docs/images/style-modern-line.png" alt="Modern look, line graphs" width="412"> |
| **Modern**, bar graphs | <img src="docs/images/style-modern-bars.png" alt="Modern look, bar graphs" width="412"> |
| **Modern**, gauges | <img src="docs/images/style-modern-gauge.png" alt="Modern look, gauges" width="412"> |
| **Modern**, CPU stacked, disk and network mirrored | <img src="docs/images/style-modern-mirrored.png" alt="Modern look, stacked and mirrored graphs" width="412"> |
| **Modern**, wider graphs, rounder and more opaque cards, current-value bar | <img src="docs/images/style-modern-bar.png" alt="Modern look, wide graphs with current-value bars" width="560"> |
| **Modern OLED**, gentle on OLED panels | <img src="docs/images/style-modern-oled.png" alt="Modern OLED look" width="412"> |
| **Classic**, like the original program | <img src="docs/images/style-classic.png" alt="Classic look" width="364"> |

<p align="center">
  <img src="docs/images/settings-graphs.png" alt="Settings window, Graphs tab" width="360">
  <img src="docs/images/settings-appearance.png" alt="Settings window, Appearance tab" width="360">
</p>

## Install

Download the setup program from the
[latest release](https://github.com/denymen/taskbar-monitor-lite/releases/latest). Needs Windows 11 and the
.NET 10 Desktop Runtime.

## Build from source

Needs Windows 11, PowerShell 7 and the .NET 10 Desktop Runtime. No SDK.

```powershell
.\build.ps1
```

```powershell
dotnet bin\TaskbarMonitorLite.dll
```

`dotnet` keeps a console window open when started this way; "Start with Windows" in the settings launches it
without one.

## Features

- Embedded in the taskbar, or floating above it.
- Area, line, bar and gauge graphs; single, stacked or mirrored; per-core CPU.
- Settings window with live preview: labels, fonts, colours, sizes, order, per-monitor placement, presets.
- Right-click menu on the graphs and the tray icon; left click opens Task Manager.
- Updates itself from GitHub releases, on request or automatically.
- Imports the basics from the original program, without modifying its files.

## Documentation

[User guide](docs/user-guide.md) · [Settings](docs/settings-reference.md) ·
[Troubleshooting](docs/troubleshooting.md) · [Architecture](docs/architecture.md) · [All docs](docs/README.md)

Working with a coding agent? It starts from [CLAUDE.md](CLAUDE.md) (or [AGENTS.md](AGENTS.md)).

## Status

Early: tried on the primary monitor of one machine. See [known gaps](docs/roadmap.md).

## Licence

[GPL-3.0](LICENSE), like the original.
