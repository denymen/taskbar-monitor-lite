# Changelog

## 0.1.0 - 2026-12-16

First release.

- Per-user installer (no admin rights needed), with optional "Start with Windows".
- About shows the version number.
- Text has a thin contrasting outline, so it stays readable over graphs of any colour (can be switched off); light text is a
  touch heavier with it.
- A look per monitor; monitor settings now follow the physical monitor, not the display number.
- "Modern OLED" preset against burn-in, and a pixel shift option.
- "Modern OLED" shows titles while pixel shift is on, and they move slightly on their own; with it off they
  appear on hover only.
- Stacked, single and mirrored layouts, per-core CPU history, inverted order.
- Title and value position, shadows, separate disk/network values.
- Fonts, custom colours, current-value bar, "Classic" and "Modern" presets.
- Live preview and About tab; Resource Monitor in the menu.
- English user interface.
- Documentation, agent instructions and skills; `build.ps1 -OutDir`, `tools\ui-test.ps1`.

### Initial version

- Taskbar graphs for CPU, memory, disk, network, GPU and GPU memory; settings window; import from the original
  program.
