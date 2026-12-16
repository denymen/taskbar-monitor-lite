# Rendering

`Renderer.Draw(bitmap, sampler, settings, scale, hovered)` paints one row of cards. The overlay and the settings
preview both call it, so what the preview shows is what the taskbar shows.

Per card, in order:

1. Rounded background. Its alpha is at least 1, because fully transparent pixels of a layered window do not
   receive the mouse.
2. History graph, clipped to the card (`DrawGraph`), and the optional current-value bar.
3. Title, value and hover detail, not clipped, so text may spill into the gap between narrow cards. With
   `TextOutline`, each visible text is first drawn eight times one pixel (at 100-199% scaling) around itself, in
   translucent black for light text and white for dark text. Light text is then drawn a second time, so it
   does not look thinner than dark text.

## Graph layouts

- **Single**: one series; DISK and NET are summed.
- **Stacked**: series accumulate. For CPU one layer per logical processor, each divided by the processor count,
  with a gradient from `Color` to `Color2`. The top layer is drawn first.
- **Mirrored**: first series up, second down from the middle.

`PerCore` (CPU) replaces history with one bar per processor.

## Scales

CPU and GPU use 100, memory and GPU memory the installed amount. DISK and NET auto-scale to the largest value in
the history (per direction when mirrored, unless `SharedScale`).

## Text placement

Title and value each go to top, middle or bottom. If both want the same row they share it (title left, value
right) when they fit, otherwise the value moves to the opposite edge.

## Units and DPI

Sizes in settings are at 100% scaling and multiplied by the taskbar's DPI. The monitor `Offset` is the exception:
physical pixels.
