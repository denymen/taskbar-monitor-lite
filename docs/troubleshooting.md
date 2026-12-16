# Troubleshooting

Errors are logged to `%TEMP%\taskbar-monitor-lite.log`.

| Problem | Try |
| --- | --- |
| Nothing on the taskbar | Is the tray icon there? Check Monitors (enabled, offset) and that a graph is enabled. |
| Graphs cover other icons | Settings > Monitors: change side or offset. |
| Graphs disappear behind the taskbar | Turn on "Embed in the taskbar". |
| Hover and right click do nothing | Turn off "Click-through". |
| GPU graphs stay at zero | The `GPU Engine` performance counters may be missing (driver, virtual machine). |
| All values zero or missing | Performance counters may be damaged; `lodctr /R` in an elevated prompt rebuilds them. |
| A console window stays open | Start through `conhost.exe --headless` or use "Start with Windows". |
| Does not start a second time | Only one instance runs; exit the first from the tray. |
| Settings look broken | Exit and delete `%LOCALAPPDATA%\TaskbarMonitorLite\settings.json`. |

When reporting an issue, include the Windows build, monitor scaling, `settings.json`, the log and a screenshot
of the taskbar.
