# Taskbar Monitor Lite

Windows 11 taskbar resource graphs (CPU, memory, disk, network, GPU, GPU memory). .NET 10, WinForms for the
overlay and tray, WPF (code only, no XAML) for the settings window. About 1,700 lines in eight `.cs` files.
GPL-3.0. Everything in the repository (code, comments, UI, docs, commits) is in **English**.

## Commands

```powershell
.\build.ps1                      # build into bin\
.\build.ps1 -OutDir D:\tmp\dev   # build elsewhere while a copy is running from bin\
dotnet bin\TaskbarMonitorLite.dll             # monitor (tray icon + taskbar graphs)
dotnet bin\TaskbarMonitorLite.dll --settings  # settings window only
.\tools\build-installer.ps1      # setup program into dist\ (needs Inno Setup 6)
.\tools\make-icons.ps1          # regenerate the icon and logo pack in assets\
.\tools\ui-test.ps1              # smoke test with throwaway settings; exit any running copy first
```

There is no SDK, no `.csproj`, no NuGet and no unit test project. `build.ps1` compiles every `*.cs` in the
root with the Roslyn that ships in PowerShell 7, referencing the installed .NET 10 Desktop Runtime,
and embeds the icons and logos from `assets\`.

## Map

| File | What lives there |
| --- | --- |
| `Program.cs` | entry point, `App` (tray menu, sampling thread, settings reload, taskbar discovery) |
| `Sampler.cs` | PDH wrapper, `History` ring buffer, one `Metric` per enabled graph |
| `Renderer.cs` | draws all graphs into one bitmap; used by the overlay and the settings preview |
| `Overlay.cs` | the layered window on one taskbar: placement, mouse, Win32 |
| `Displays.cs` | which physical monitor a display name is (EDID) |
| `Settings.cs` | settings model, load/save, defaults, import from the original program, presets |
| `SettingsWindow.cs` | WPF settings UI with live preview (separate process) |
| `Updater.cs` | finds, verifies and starts a newer release |

Deeper: [docs/architecture.md](docs/architecture.md), [docs/windows-integration.md](docs/windows-integration.md),
[docs/settings-reference.md](docs/settings-reference.md), [docs/performance.md](docs/performance.md).

## Rules that are easy to break

- **Low CPU is the point of the project.** No window enumeration, no system-wide event hooks, no short polling
  timers. See the budget in `docs/performance.md`.
- **The UI thread must not block** while the overlay is a child of Explorer's taskbar: the input queues are
  joined. Slow work (PDH collect) stays on the sampling thread.
- **`lock (sampler)`** around anything that reads `Sampler.Metrics` for drawing.
- The global usings are injected by `build.ps1` (`System`, `System.IO`, `System.Linq`, `System.Threading`,
  `System.Collections.Generic`); don't expect a project file to add others.
- WinForms and WPF type names collide (`Button`, `Color`, `Image`...). `SettingsWindow.cs` imports WPF and
  aliases WinForms as `Forms`; qualify where ambiguous.
- Settings files of earlier versions must keep loading: add properties with defaults, fix up in
  `Settings.Sanitize()`, don't rename or repurpose existing ones.
- Never write into the original program's folder (`%LOCALAPPDATA%\Programs\taskbar-monitor`).
- Use `TASKBARMONITORLITE_HOME` when experimenting, so real settings stay untouched.
- A running copy locks `bin\TaskbarMonitorLite.dll`.
- Agents running inside a sandboxed desktop app may see a private copy of `%LOCALAPPDATA%` and `HKCU`; anything
  meant for the user (autostart, the long-running monitor) should be started from their own terminal.

## Before saying something is done

1. `.\build.ps1` finishes without errors or new warnings.
2. For anything visible: run it and look (screenshot), with `tools\ui-test.ps1` or by hand.
3. For anything in the sampling or drawing path: measure CPU as in `docs/performance.md`.
4. After every change and every fix, review the docs (`README.md`, `docs/`, this file, the skills) and correct
   or update whatever no longer matches, then add a line to `CHANGELOG.md`.

## Skills

`.claude/skills/`: `build-and-run`, `ui-test`, `add-setting`, `add-metric`, `performance-check`,
`release`.
