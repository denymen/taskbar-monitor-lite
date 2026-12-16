# Development

## Requirements

Windows 11, PowerShell 7, .NET 10 Desktop Runtime. No .NET SDK or Visual Studio.

## How the build works

`build.ps1` loads `Microsoft.CodeAnalysis.CSharp.dll` from the PowerShell folder, references every managed DLL of
`Microsoft.WindowsDesktop.App` and `Microsoft.NETCore.App` 10.x, injects a few global usings, compiles `*.cs` in
the repository root (unsafe code and nullable enabled) and writes the DLL plus a `runtimeconfig.json`.

Consequences:

- The C# version is whatever that PowerShell's Roslyn supports.
- There is no IDE project file; editors will not resolve references out of the box.
- New source files go in the root (subfolders are not compiled).
- There is no version file: the version is set in `build.ps1`.

If the project outgrows this, adding a `.csproj` for the SDK is the natural step; keep `build.ps1` working or
remove it deliberately.

## Release

1. Raise the version in `build.ps1` and date its section in `CHANGELOG.md`.
2. Commit, push, then push a `v<version>` tag.

`.github/workflows/release.yml` builds the installer on `windows-latest` and publishes the release with the
changelog section as its description. Running the workflow by hand builds without publishing. Locally,
`.\tools\build-installer.ps1` (needs Inno Setup 6) puts the setup program in `dist\`. Agents follow the
`release` skill.

## Testing

There are no unit tests. `tools\ui-test.ps1` is a smoke test with screenshots; CPU is measured by hand
([performance.md](performance.md)). Good first candidates for unit tests: `History`, `Settings.Sanitize`,
settings round-trips and the rate formatting.

## Style

English everywhere, nullable reference types, file-scoped namespaces, short comments that explain why.
See `.editorconfig`.

## Commits

Imperative subject line, one topic per commit, update docs and `CHANGELOG.md` in the same commit.
