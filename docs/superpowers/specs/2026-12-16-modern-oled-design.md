# "Modern OLED" preset (short design, approved 2026-12-16)

**Intent.** One button that turns the Modern look into one that is gentle on OLED panels (less burn-in).

**Approaches.** (1) Looks-only preset: simplest, but every edge stays on the same pixels.
(2) Preset plus pixel shift: also moves static edges, near-zero CPU. **Chosen.**
(3) A draw-time override toggle: keeps custom settings, but more code and colour pickers would seem dead.

**Design.**
- Button "Modern OLED" under "Modern (default)" on the Appearance tab.
- Dark theme, opaque pure black cards, dimmed grey text, titles on hover only, no title ghost,
  line graphs, muted colours that avoid green.
- New setting `PixelShift` (off by default, own check box). The preset turns it on. The graphs move by
  1-2 px every few minutes, from the clock at render time: no new timer.
- "Modern (default)" restores everything, including pixel shift. Like the other presets, it overwrites custom colours.

**Non-goals.** Darkening or hiding the taskbar itself.

## Change: titles always on (approved 2026-12-16)

The preset shows titles while `PixelShift` is on; with it off they are hover-only again (new setting
`TitlesNeedShift`, set by the preset). To limit wear from the static text, `PixelShift` also moves
each title inside its card (±2 px across, ±1 px down, one pixel every 5 minutes, from the clock at render
time). Considered and dropped: relying on the window shift alone, as 1 px leaves most of a glyph in place.
