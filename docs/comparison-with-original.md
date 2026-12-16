# Comparison with the original

The original is [leandrosa81/taskbar-monitor](https://github.com/leandrosa81/taskbar-monitor). This project is a
rewrite: no source files were copied, but the feature set and several behaviours follow it.

| | Original | Lite |
| --- | --- | --- |
| Runtime | .NET Framework 4.7 | .NET 10 |
| Windows | 10 (deskband) and 11 | 11 only |
| Settings window | WinForms, Apply/OK | WPF Fluent, live preview, applied immediately |
| Graph types | single, stacked, mirrored | the same, plus line, bars, gauge and per-core bars |
| Theme | one global, custom colours and fonts | per-graph colours plus global overrides; "Classic" preset |
| Sampling thread | timer | dedicated thread, GPU sampled less often |
| Vertical taskbar | yes | no |
| Installer / uninstaller | yes | no (build from source) |
| Visual monitor layout picker | yes | list |
| Error report window | yes | log file |

Differences in the original's code that cost CPU, as read from its source: it walks the whole window tree every
4 seconds to find the taskbars, hooks system-wide window events, polls the cursor every 50 ms for hover on
Windows 11, and re-adds performance counters every 30 seconds. How much each contributes was not measured
separately.
