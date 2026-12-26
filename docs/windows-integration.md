# Windows integration

## Finding taskbars

`FindWindowEx` for `Shell_TrayWnd` (primary) and `Shell_SecondaryTrayWnd` (others), once per tick. No window
enumeration.

## Placement

Right side of the primary bar: left of `TrayNotifyWnd`. Secondary bars have no such window, so a fixed
clock-sized gap (100 px at 100% scaling) is left. Left side: the taskbar's left edge. Both plus `Offset`.

## Embedded mode (default)

The layered window gets `WS_CHILD` and `SetParent(taskbar)`, then is raised above the taskbar's XAML surface on
every render. It moves, hides and dies with the taskbar, so it cannot end up behind it or above a fullscreen app.

`SetParent` can fail (seen once on the primary bar, with the monitor started seconds after Explorer). The child then
sits on the desktop and its bar-relative position lands in the top left of the screen. Every render therefore checks the
parent, retries, and keeps the window hidden until it succeeds; the first failure is logged.

The price: parenting across processes joins the input queues with Explorer. If this process's UI thread hangs,
the taskbar can hang too. Keep that thread free of slow calls.

This relies on undocumented window classes and behaviour; a Windows update can break it.

## Floating mode

A topmost window over the taskbar. It is hidden by hand when a fullscreen window covers the monitor, the taskbar
is hidden or slid away, and raised again on foreground changes (`EVENT_SYSTEM_FOREGROUND`, the only hook).

## Explorer restart

Embedded windows are destroyed with their taskbar; `SyncTaskbars` notices (`IsWindow`) and creates new ones.
Not yet verified on a real restart.

## Mouse

`WM_MOUSEMOVE` plus `TrackMouseEvent` for hover, `WM_MOUSEACTIVATE` returns "no activate". `ClickThrough` adds
`WS_EX_TRANSPARENT`.

## Headless start

`dotnet.exe` is a console program. `conhost.exe --headless` hides the console without a separate app host.

## Counters

PDH with English paths (works on localized Windows). Wildcard counters pick up new instances on each collect.
GPU engine instances are per process and engine; they are summed per engine type and the busiest type is shown.
Total dedicated GPU memory comes from `HardwareInformation.qwMemorySize` in the display adapter registry keys.
