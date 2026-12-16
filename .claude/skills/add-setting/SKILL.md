---
name: add-setting
description: Use when adding a user option (look, behaviour, per-graph or per-monitor setting).
---

# Add a setting

1. `Settings.cs`: add the property with a default to `Settings`, `CounterSettings` or `MonitorSettings`.
   Clamp numbers in `Sanitize()`. Old settings files must still load.
2. Presets: decide whether `ApplyModern()` and `ApplyClassic()` should set it.
3. Use it: `Renderer.cs` (looks), `Overlay.cs` (placement, mouse), `Sampler.cs` or `Program.cs` (behaviour).
4. `SettingsWindow.cs`: add a control with `Check`, `Choice`, `Number`, `ColorRow`, `FontRow` or `ThemeColor`.
   They save and refresh the preview by themselves.
5. If it changes **what is sampled**, add it to the key in `SettingsWindow.Restart()`; otherwise the preview
   keeps the old sampler.
6. Document it in `docs/settings-reference.md`, add a `CHANGELOG.md` line, then use the `ui-test` skill.
