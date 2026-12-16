---
name: add-metric
description: Use when adding a new graph, such as temperature, battery or a single network adapter.
---

# Add a metric

1. `Settings.cs`: add the id to `Settings.Ids` and a colour to `Preset()`. `Sanitize()` adds the graph to
   existing settings files. If it has two series, extend `CounterSettings.TwoSeries`.
2. `Sampler.cs`:
   - constructor: register the PDH counter (`_fast` for cheap ones, `_gpu` or a new query for costly ones) and
     set `FixedMax` (0 means auto-scale);
   - `Store()`: push samples into `m.Series`, set `m.Text` and optionally `m.Detail`.
   Use English counter paths (`PdhAddEnglishCounter`), so localized Windows works.
3. `SettingsWindow.cs`: `Detail()` shows the common options automatically; add special ones if needed.
4. Don't allocate per sample in loops over wildcard instances.
5. Update `README.md`, `docs/settings-reference.md`, `CHANGELOG.md`; run the `performance-check` and `ui-test`
   skills.
