# Builds with the Roslyn compiler that ships inside PowerShell 7: no .NET SDK needed, only the .NET Desktop Runtime.
# -OutDir builds somewhere else, so a running copy does not lock the output.
param([string]$OutDir = (Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference = 'Stop'
$root = 'C:\Program Files\dotnet\shared'
$version = (Get-ChildItem "$root\Microsoft.WindowsDesktop.App" -Directory | Where-Object Name -like '10.*' |
    Sort-Object { [version]$_.Name } | Select-Object -Last 1).Name
$out = $OutDir
New-Item -ItemType Directory -Force $out | Out-Null

Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll", "$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"

$references = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
# Desktop first: it wins when both folders carry an assembly with the same name.
$seen = @{}
foreach ($dll in Get-ChildItem "$root\Microsoft.WindowsDesktop.App\$version", "$root\Microsoft.NETCore.App\$version" -Filter *.dll) {
    if ($seen[$dll.Name]) { continue }
    try { [void][System.Reflection.AssemblyName]::GetAssemblyName($dll.FullName) } catch { continue } # skip native dlls
    $seen[$dll.Name] = $true
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($dll.FullName))
}

$parse = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion('Latest')
$trees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
# The one place the version is set; About, the update check and the installer all read it from the DLL.
$usings = 'global using System; global using System.IO; global using System.Linq; global using System.Threading; global using System.Collections.Generic; [assembly: System.Reflection.AssemblyVersion("0.3.2")] [assembly: System.Reflection.AssemblyFileVersion("0.3.2")]'
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([string]$usings, $parse))
foreach ($file in Get-ChildItem $PSScriptRoot -Filter *.cs) {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $parse, $file.FullName))
}

$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new('WindowsApplication').
    WithAllowUnsafe($true).WithOptimizationLevel('Release').WithNullableContextOptions('Enable')
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('TaskbarMonitorLite', $trees, $references, $options)
# The icons and logos travel inside the DLL, under their file names.
$resources = foreach ($path in 'app.ico', 'tray.ico', 'tray-light.ico', 'logo\logo-on-dark.png', 'logo\logo-on-light.png', 'claude.png') {
    $file = "$PSScriptRoot\assets\$path"
    $name = Split-Path $path -Leaf
    [Microsoft.CodeAnalysis.ResourceDescription]::new($name, [Func[IO.Stream]] { [IO.File]::OpenRead($file) }.GetNewClosure(), $true)
}
$result = [Microsoft.CodeAnalysis.FileSystemExtensions]::Emit($compilation, "$out\TaskbarMonitorLite.dll", [NullString]::Value, [NullString]::Value, [NullString]::Value,
    [Microsoft.CodeAnalysis.ResourceDescription[]]$resources)
$result.Diagnostics | Where-Object Severity -in 'Error', 'Warning' | ForEach-Object { $_.ToString() }
if (-not $result.Success) { throw 'Build failed' }

@{ runtimeOptions = @{ tfm = 'net10.0'; framework = @{ name = 'Microsoft.WindowsDesktop.App'; version = '10.0.0' } } } |
    ConvertTo-Json -Depth 4 | Set-Content "$out\TaskbarMonitorLite.runtimeconfig.json"
"Built $out\TaskbarMonitorLite.dll (run: dotnet TaskbarMonitorLite.dll)"
