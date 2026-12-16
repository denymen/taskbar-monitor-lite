# Smoke test on a real desktop: builds a separate dev copy, runs it with throwaway settings, opens every
# settings tab and saves screenshots. Does not touch the user's settings.
# Exit the installed copy first (tray menu > Exit): only one monitor instance can run at a time.
param([string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'tbml-ui-test'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dll = "$Out\bin\TaskbarMonitorLite.dll"

$running = Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object CommandLine -match 'TaskbarMonitorLite\.dll'
if ($running) { throw "A copy is already running (PID $($running.ProcessId -join ', ')). Exit it first." }

Remove-Item -Recurse -Force "$Out\home" -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$Out\home" | Out-Null
& "$root\build.ps1" -OutDir "$Out\bin"

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type 'using System.Runtime.InteropServices; public static class Native {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool PrintWindow(System.IntPtr h, System.IntPtr dc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out Rect r);
  public struct Rect { public int Left, Top, Right, Bottom; } }'
[Native]::SetProcessDPIAware() | Out-Null

function Save-Taskbar($name) {
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $height = [int]($screen.Height - [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea.Height)
    if ($height -le 0) { return }
    $bitmap = [System.Drawing.Bitmap]::new($screen.Width, $height)
    [System.Drawing.Graphics]::FromImage($bitmap).CopyFromScreen($screen.Left, $screen.Bottom - $height, 0, 0, $bitmap.Size)
    $bitmap.Save("$Out\$name.png")
}
function Save-Window($handle, $name) {
    $r = New-Object Native+Rect
    [Native]::GetWindowRect($handle, [ref]$r) | Out-Null
    $bitmap = [System.Drawing.Bitmap]::new($r.Right - $r.Left, $r.Bottom - $r.Top)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    [Native]::PrintWindow($handle, $dc, 2) | Out-Null
    $graphics.ReleaseHdc($dc)
    $bitmap.Save("$Out\$name.png")
}
function Find-Named($element, $name) {
    $element.FindFirst('Descendants', [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name))
}

$log = Join-Path ([IO.Path]::GetTempPath()) 'taskbar-monitor-lite.log'
$logBefore = if (Test-Path $log) { (Get-Item $log).Length } else { 0 }
$env:TASKBARMONITORLITE_HOME = "$Out\home"
$app = $window = $null
try {
    $app = Start-Process dotnet -ArgumentList "`"$dll`"" -PassThru -WindowStyle Hidden
    Start-Sleep 20
    Save-Taskbar 'taskbar'
    $window = Start-Process dotnet -ArgumentList "`"$dll`" --settings" -PassThru -WindowStyle Hidden
    Start-Sleep 8
    $window.Refresh()
    $element = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle)
    foreach ($tab in 'General', 'Graphs', 'Appearance', 'Monitors', 'About') {
        (Find-Named $element $tab).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep 2
        Save-Window $window.MainWindowHandle "tab-$tab"
        if ($window.HasExited -or $app.HasExited) { throw "A process exited on tab $tab" }
    }
}
finally {
    $env:TASKBARMONITORLITE_HOME = $null
    foreach ($p in $window, $app) { if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id } }
}
if ((Test-Path $log) -and (Get-Item $log).Length -gt $logBefore) { Get-Content $log -Tail 20; throw 'Errors were logged' }
"OK. Screenshots in $Out"
