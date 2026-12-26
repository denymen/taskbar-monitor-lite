using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarMonitorLite;

/// <summary>
/// Layered window showing the cards on one taskbar. Embedded: a child of the taskbar, so it lives and dies with it.
/// Floating: a separate topmost window placed over the taskbar.
/// </summary>
sealed class Overlay : NativeWindow, IDisposable
{
    const int WsPopup = unchecked((int)0x80000000), WsChild = 0x40000000;
    const int ExLayered = 0x80000, ExTransparent = 0x20, ExToolWindow = 0x80, ExNoActivate = 0x08000000, ExTopMost = 8;

    public nint Taskbar { get; }
    public bool Embedded { get; }
    public bool ClickThrough { get; }
    readonly bool _primary;
    readonly App _app;
    Bitmap? _bitmap;
    bool _visible, _tracking, _attachFailed;
    int _hovered = -1, _cell;

    public Overlay(App app, nint taskbar, bool primary, Settings settings)
    {
        _app = app;
        Taskbar = taskbar;
        _primary = primary;
        Embedded = settings.Embedded;
        ClickThrough = settings.ClickThrough;
        CreateHandle(new CreateParams
        {
            Style = WsPopup,
            ExStyle = ExLayered | ExToolWindow | ExNoActivate
                      | (ClickThrough ? ExTransparent : 0) | (Embedded ? 0 : ExTopMost),
        });
        if (Embedded)
        {
            SetWindowLongPtr(Handle, -16, WsChild);
            Attach();
        }
    }

    /// <summary>
    /// SetParent can fail, for instance while Explorer is still starting. The window would then sit on the desktop,
    /// reading its taskbar position as a screen position, so this is checked on every render and retried.
    /// </summary>
    bool Attach()
    {
        if (GetAncestor(Handle, 1) == Taskbar) return true; // 1: the parent
        SetParent(Handle, Taskbar);
        int error = Marshal.GetLastWin32Error();
        if (GetAncestor(Handle, 1) == Taskbar) return true;
        if (!_attachFailed) App.Log(new InvalidOperationException($"Could not attach to the taskbar (error {error}), retrying."));
        _attachFailed = true;
        return false;
    }

    public bool Alive => Handle != 0 && IsWindow(Handle);

    public void Raise() => SetWindowPos(Handle, Embedded ? 0 : -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // top, no move/size/activate

    public void Render(Sampler sampler, Settings settings, bool fullscreen)
    {
        if (!GetWindowRect(Taskbar, out var bar)) return;
        var screen = Screen.FromHandle(Taskbar);
        var monitor = settings.For(Displays.Get(screen.DeviceName).Id);
        settings = settings.With(monitor.Look);
        bool show = (settings.AllMonitors || monitor.Enabled) && sampler.Metrics.Count > 0;
        // An embedded window follows the taskbar by itself; a floating one has to be hidden by hand.
        if (show && !Embedded)
            show = !fullscreen && IsWindowVisible(Taskbar)
                   && Rectangle.Intersect(screen.Bounds, bar.ToRectangle()).Height > (bar.Bottom - bar.Top) / 2;
        if (show && Embedded) show = Attach();
        if (!show)
        {
            if (_visible) ShowWindow(Handle, 0);
            _visible = false;
            return;
        }

        float scale = GetDpiForWindow(Taskbar) / 96f;
        _cell = (int)(settings.GraphWidth * scale) + (int)(settings.Spacing * scale);
        var size = new Size(Math.Max(1, Renderer.Width(settings, sampler.Metrics.Count, scale)), bar.Bottom - bar.Top);
        if (_bitmap == null || _bitmap.Size != size)
        {
            _bitmap?.Dispose();
            _bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        }
        lock (sampler) Renderer.Draw(_bitmap, sampler, settings, scale, _hovered);

        // Right side: left of the notification area on the main bar, a clock-sized gap on the others.
        int reserved = (int)(100 * scale);
        if (_primary)
        {
            var tray = FindWindowEx(Taskbar, 0, "TrayNotifyWnd", null);
            if (tray != 0 && GetWindowRect(tray, out var t)) reserved = bar.Right - t.Left;
        }
        int x = monitor.Side == Side.Left
            ? bar.Left + monitor.Offset
            : bar.Right - reserved - size.Width - monitor.Offset;
        var at = Embedded ? new Point(x - bar.Left, 0) : new Point(x, bar.Top);
        if (settings.PixelShift) at.Offset(Shift(Environment.TickCount64));
        Present(at, _bitmap);
        if (!_visible)
        {
            ShowWindow(Handle, 4); // show without activating
            _visible = true;
        }
        if (Embedded) Raise(); // stay above the taskbar's own XAML surface
    }

    /// <summary>A slow square orbit, one step every three minutes, so static edges don't stay on the same pixels.</summary>
    static Point Shift(long milliseconds)
    {
        ReadOnlySpan<(int X, int Y)> orbit = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
        var (x, y) = orbit[(int)(milliseconds / 180_000 % orbit.Length)];
        return new Point(x, y);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case 0x200: // mouse move
                if (!_tracking)
                {
                    var track = new TrackMouse { Size = (uint)Marshal.SizeOf<TrackMouse>(), Flags = 2, Window = Handle };
                    _tracking = TrackMouseEvent(ref track);
                }
                Hover(_cell > 0 ? (short)(m.LParam & 0xFFFF) / _cell : -1);
                break;
            case 0x2A3: // mouse left
                _tracking = false;
                Hover(-1);
                break;
            case 0x21: // a click must not take the focus
                m.Result = 3;
                return;
            case 0x205: // right button up
                _app.ShowMenu();
                return;
            case 0x202: // left button up
                App.OpenTaskManager();
                return;
        }
        base.WndProc(ref m);
    }

    void Hover(int card)
    {
        if (card == _hovered) return;
        _hovered = card;
        _app.Redraw(this);
    }

    void Present(Point at, Bitmap bitmap)
    {
        var screenDc = GetDC(0);
        var memory = CreateCompatibleDC(screenDc);
        var handle = bitmap.GetHbitmap(Color.FromArgb(0));
        var previous = SelectObject(memory, handle);
        var size = bitmap.Size;
        var source = Point.Empty;
        var blend = new Blend { Alpha = 255, Format = 1 };
        UpdateLayeredWindow(Handle, screenDc, ref at, ref size, memory, ref source, 0, ref blend, 2);
        SelectObject(memory, previous);
        DeleteObject(handle);
        DeleteDC(memory);
        ReleaseDC(0, screenDc);
    }

    public void Dispose()
    {
        if (Alive) DestroyHandle();
        _bitmap?.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend { public byte Op, Flags, Alpha, Format; }

    [StructLayout(LayoutKind.Sequential)]
    struct TrackMouse { public uint Size, Flags; public nint Window; public uint Time; }

    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowEx(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern bool IsWindow(nint window);
    [DllImport("user32.dll", SetLastError = true)] static extern nint SetParent(nint child, nint parent);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] static extern nint SetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TrackMouse track);
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(nint window, nint screen, ref Point at, ref Size size, nint source, ref Point sourceAt, int key, ref Blend blend, int flags);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
}
