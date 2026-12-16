# Architecture

## Processes

```mermaid
flowchart LR
    subgraph Monitor process
        T[sampling thread<br>Sampler] -->|BeginInvoke| U[UI thread<br>App + Overlays]
    end
    subgraph Settings process
        W[SettingsWindow<br>own Sampler for preview]
    end
    W -->|writes| F[(settings.json)]
    F -->|FileSystemWatcher| U
```

The settings window is a separate process (`--settings`) so WPF's memory is freed when it closes and it can
never stall the monitor. The only channel between them is the settings file, written atomically through a
temporary file. Each mode has its own single-instance mutex.

## Data flow

1. `Sampler.Sample()` collects PDH queries outside the drawing lock, then pushes values into `History` ring
   buffers under `lock (sampler)`.
2. `App.RenderAll()` on the UI thread syncs the overlays with the existing taskbars and renders each.
3. `Overlay.Render()` computes size and position from the taskbar rectangle and its DPI, has `Renderer.Draw()`
   paint a premultiplied ARGB bitmap, and presents it with `UpdateLayeredWindow`.

## Reload

A settings change rebuilds the `Sampler` and the overlays (debounced by 250 ms). This is simple and rare, but it
resets the graph history.

## Updates

`Updater` asks the GitHub releases API, downloads the setup program, verifies its digest and starts it with
`/VERYSILENT /UPDATE=<folder>`. The monitor exits (the settings window asks it to through the named event
`TaskbarMonitorLite.Exit`). Setup waits for both mutexes, installs, and starts the monitor from that folder again,
whether or not it succeeded; only after success it adds `--updated`, which shows the notification.

## Types

| Type | Role |
| --- | --- |
| `App : ApplicationContext` | lifetime, tray, thread, watcher |
| `Sampler`, `Sampler.Metric` | enabled metrics, their history and texts |
| `PdhQuery` | minimal PDH wrapper reusing one native buffer |
| `History` | fixed-size ring buffer |
| `Renderer` | stateless drawing |
| `Overlay : NativeWindow` | one window per taskbar |
| `Settings`, `CounterSettings`, `MonitorSettings` | persisted model |
| `SettingsWindow : Window` | UI built in code |
| `Updater`, `Release` | check, download and start an update |
