# Roadmap and known gaps

## Not yet verified

- hover and right-click menu
- secondary monitors and mixed DPI
- floating mode with fullscreen apps, auto-hide taskbar
- Explorer restart, sleep and resume, long runs

## Known limitations

- Windows 11 only; horizontal taskbar only.
- A settings change resets graph history.
- Secondary taskbars use a fixed gap for the clock.
- Version number is not set (About shows 0.0.0).
- GPU memory total adds up all adapters.

## Ideas

- Unit tests and a CI build on `windows-latest`
- Releases with a prebuilt package, then a working update check
- Temperatures, battery, per-adapter network
- Own tray icon
- Localization (the UI is English only)
