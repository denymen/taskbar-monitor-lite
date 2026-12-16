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
- The assembly has no version attribute yet, so About shows 0.0.0.

If the project outgrows this, adding a `.csproj` for the SDK is the natural step; keep `build.ps1` working or
remove it deliberately.

## Testing

There are no unit tests. `tools\ui-test.ps1` is a smoke test with screenshots; CPU is measured by hand
([performance.md](performance.md)). Good first candidates for unit tests: `History`, `Settings.Sanitize`,
settings round-trips and the rate formatting.

## Style

English everywhere, nullable reference types, file-scoped namespaces, short comments that explain why.
See `.editorconfig`.

## Commits

Imperative subject line, one topic per commit, update docs and `CHANGELOG.md` in the same commit.
