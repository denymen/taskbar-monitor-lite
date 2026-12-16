# Auto Update Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Check, download and install new releases, on request or automatically.

**Architecture:** `Updater.cs` talks to GitHub and starts the release's setup program silently with `/UPDATE=<dir>`.
The app exits; setup waits for it, installs and starts the monitor again, also when the install fails.

**Spec:** [2026-12-16-auto-update-design.md](../specs/2026-12-16-auto-update-design.md)

## Global Constraints

- Setting `AutoUpdate`, default off. UI and docs in English. No new dependency, no short polling timer.
- No commit, tag or release without the user's yes.

## Review Focus

1. Install fails: the monitor comes back and the same version is not retried automatically (no restart loop).
2. Wrong or missing digest: nothing runs.
3. "Start with Windows" switched off in the app stays off after an update.
4. Settings window open during an automatic check: nothing is installed.
5. Running from `bin\`: never installs.

### Task 1: Updater

**Files:** Create `Updater.cs`; throwaway test in the session scratchpad (the project has no test project).

**Produces:** `Updater.Parse(string json) -> Release(Version Version, string Url, string Sha256)`,
`Latest() -> Task<Release?>`, `Download(Release) -> Task<string>`, `Install(string setup)`, `CanInstall`, `Current`,
`ExitSignal()`.

- [ ] Failing test: parse tag/asset/digest; download from a local server with right and wrong digest.
- [ ] Implement until it passes.

### Task 2: App, settings window, installer, docs

**Files:** Modify `Settings.cs`, `Program.cs`, `SettingsWindow.cs`, `installer/setup.iss`, `CHANGELOG.md`, docs.

- [ ] `Settings.AutoUpdate`; About checkbox and "Download and install" button.
- [ ] `App`: exit event, hourly timer (first after 3 minutes, one check a day).
- [ ] `setup.iss`: with `/UPDATE`, wait for the mutexes; restart in `DeinitializeSetup`.
- [ ] Verify: build without warnings, installer compiles, silent update with a throwaway AppId, UI screenshot.
