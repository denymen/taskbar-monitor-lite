# Settings reference

File: `%LOCALAPPDATA%\TaskbarMonitorLite\settings.json` (folder overridable with `TASKBARMONITORLITE_HOME`).
The monitor watches it and reloads on change. Missing properties get defaults; out-of-range numbers are clamped;
an unreadable file is replaced in memory by the defaults.

## General

| Property | Default | Range | Meaning |
| --- | --- | --- | --- |
| `PollSeconds` | 1 | 1–60 (slider: 1–10) | sampling and redraw interval |
| `HistorySize` | 40 | 10–300 | samples per graph |
| `Embedded` | true | | child of the taskbar; false: topmost window above it |
| `ClickThrough` | false | | mouse passes through: no hover, no menu on graphs |
| `AllMonitors` | false | | show on every taskbar, ignoring per-monitor `Enabled` |

## Appearance

| Property | Default | Range | Meaning |
| --- | --- | --- | --- |
| `Theme` | `Auto` | `Auto`, `Dark`, `Light` | `Auto` follows the Windows system theme |
| `GraphWidth` | 64 | 30–200 | width of one graph, at 100% scaling |
| `Spacing` | 4 | 0–30 | gap between graphs |
| `CornerRadius` | 6 | 0–16 | |
| `CardOpacity` | 35 | 0–100 | background opacity, percent |
| `CurrentBar` | false | | bar with the current level at the right edge |
| `TitleFont`, `TitleFontSize`, `TitleBold` | Segoe UI, 11, false | size 8–22 px | |
| `ValueFont`, `FontSize`, `ValueBold` | Segoe UI Semibold, 11, false | size 8–22 px | |
| `TitleColor`, `TitleShadowColor`, `ValueColor`, `ValueShadowColor`, `CardColor`, `BarColor` | empty | `#RRGGBB` or `#AARRGGBB` | empty follows the theme (`BarColor`: the graph colour) |

## Per graph (`Counters`, listed in display order)

| Property | Default | Meaning |
| --- | --- | --- |
| `Id` | | `CPU`, `MEM`, `DISK`, `NET`, `GPU 3D`, `GPU MEM` |
| `Enabled` | true | |
| `Style` | `Area` | `Area`, `Line`, `Bars`, `Gauge` |
| `Layout` | `Mirrored` for DISK/NET, else `Single` | `Single`, `Stacked` (CPU: one layer per core), `Mirrored` |
| `PerCore` | false | CPU: instant bar per core instead of history |
| `Invert` | false | reverse series or core order |
| `SharedScale` | false | DISK/NET mirrored: same scale both ways |
| `Title`, `Value` | `Always` | `Always`, `Hover`, `Never` |
| `TitlePosition`, `ValuePosition` | `Top`, `Bottom` | `Top`, `Middle`, `Bottom` |
| `TitleShadow`, `ValueShadow` | true | faint shadow hint while a hover-only text is hidden |
| `Summary` | true | DISK/NET: one summed value, or both separately |
| `Color`, `Color2` | per graph, `#F0A030` | main colour; write/upload or the far end of the per-core gradient |

## Per monitor (`Monitors`, keyed by device name such as `\\.\DISPLAY1`)

| Property | Default | Meaning |
| --- | --- | --- |
| `Enabled` | true | |
| `Side` | `Right` | `Left` or `Right` end of the taskbar |
| `Offset` | 0 | extra distance from that end, in physical pixels |

## Example

```json
{
  "PollSeconds": 2,
  "Theme": "Dark",
  "Counters": [
    { "Id": "CPU", "Layout": "Stacked", "Color": "#3A9BE8" },
    { "Id": "NET", "Summary": false },
    { "Id": "GPU MEM", "Enabled": false }
  ],
  "Monitors": { "\\\\.\\DISPLAY1": { "Side": "Left" } }
}
```

Graphs not listed are appended with defaults.

## Import from the original program

On first start, if `%LOCALAPPDATA%\Programs\taskbar-monitor\config.json` exists, the poll time, history size,
enabled graphs, graph layout and per-monitor side are taken over. The "Classic" preset also reads its
`theme.json`. Neither file is modified.
