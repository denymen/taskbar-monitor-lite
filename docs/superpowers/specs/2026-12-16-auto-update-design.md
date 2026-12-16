# Auto update (approved 2026-12-16)

## Intent

Users get a new version without downloading and running the setup program by hand.

Non-goals: signing, delta updates, pre-releases, downgrade, updating dev builds. Anti-goal: anything that costs
idle CPU or blocks the UI thread.

## Approaches

1. **Run the release's setup program silently (chosen).** Keeps the Apps list entry and uninstaller correct.
2. Replace the DLL in place. No installer run, but the version in the Apps list goes stale and a locked file or
   half-written copy has to be handled by hand.

## Behaviour

- About: "Check for updates" shows a "Download and install <version>" button when the latest release is newer.
- About: checkbox "Install updates automatically", default **off** (setting `AutoUpdate`).
- On: the monitor checks a few minutes after start and then daily; installs without asking. It waits while the
  settings window is open.
- Only an installed copy (uninstaller beside the DLL) can install.
- The setup program's SHA-256 is checked against the digest GitHub reports; no digest or a mismatch: no install.
- A silent update leaves "Start with Windows" as it is and restarts the monitor.
- Failure keeps the old version: shown in About for a manual check, logged for an automatic one.
