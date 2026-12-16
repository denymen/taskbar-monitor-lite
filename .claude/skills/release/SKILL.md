---
name: release
description: Use when releasing a new version of Taskbar Monitor Lite, or when the Release workflow fails.
---

# Release

Pushing a `v<version>` tag publishes: `.github/workflows/release.yml` builds the installer and creates the GitHub
release. Never upload a locally built installer.
Installed copies update from the latest release: keep the `v<version>` tag and the `*-setup.exe` asset name.

1. Be on an up to date `main` with a clean tree.
2. Pick the version from the `## Unreleased` entries in `CHANGELOG.md` (features: minor, fixes only: patch) and
   confirm it with the user.
3. Set it in `build.ps1` (both assembly attributes). Turn `## Unreleased` into `## <version> - <yyyy-mm-dd>`.
4. Check locally:
   ```powershell
   .\tools\build-installer.ps1
   .\tools\release-notes.ps1 -Version <version>
   ```
   Run the `ui-test` skill if drawing, placement or settings changed since the last tag.
5. Commit ("Release <version>") and push `main`.
6. Publishing is public: get the user's yes, then
   ```powershell
   git tag v<version>
   git push origin v<version>
   ```
7. Watch it (`gh run watch`), then check `gh release view v<version>` lists the setup program.

If the workflow fails, nothing is published. Fix it on `main`; delete and re-push the tag only with the user's
permission. `gh workflow run release.yml` does a dry run that builds without publishing.
