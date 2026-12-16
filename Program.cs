using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitorLite;

sealed class App : ApplicationContext
{
    readonly NotifyIcon _icon;
    readonly ContextMenuStrip _menu = new();
    readonly List<Overlay> _overlays = [];
    readonly Control _ui = new(); // marshals work back to the UI thread
    readonly WinEventProc _onForeground; // field keeps the delegate alive
    readonly nint _hook;
    readonly FileSystemWatcher _watcher;
    readonly System.Windows.Forms.Timer _reload = new() { Interval = 250 };
    readonly AutoResetEvent _wake = new(false);
    static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(3);
    readonly System.Windows.Forms.Timer _update = new() { Interval = (int)FirstCheck.TotalMilliseconds };
    readonly EventWaitHandle _exitSignal = Updater.ExitSignal();
    readonly RegisteredWaitHandle _exitWait;
    DateTime _checked;
    volatile bool _exiting;
    Settings _settings = null!;
    Sampler _sampler = null!;

    public App()
    {
        _ = _ui.Handle;
        _menu.Items.Add("Settings…", null, (_, _) => OpenSettings(""));
        _menu.Items.Add("Task Manager", null, (_, _) => OpenTaskManager());
        _menu.Items.Add("Resource Monitor", null, (_, _) => Process.Start(new ProcessStartInfo("resmon.exe") { UseShellExecute = true }));
        _menu.Items.Add("About…", null, (_, _) => OpenSettings("--about"));
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());
        _icon = new NotifyIcon { Icon = TrayIcon(), Text = "Taskbar Monitor Lite", ContextMenuStrip = _menu, Visible = true };
        _icon.DoubleClick += (_, _) => OpenSettings("");
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

        Directory.CreateDirectory(Settings.Folder);
        if (!File.Exists(Settings.FilePath)) Settings.Default().Save();
        Reload();

        // The settings window is its own process; it only writes the file, which we pick up here.
        _reload.Tick += (_, _) => { _reload.Stop(); Reload(); };
        _watcher = new FileSystemWatcher(Settings.Folder, "settings.json") { SynchronizingObject = _ui };
        _watcher.Changed += (_, _) => _reload.Start();
        _watcher.Created += (_, _) => _reload.Start();
        _watcher.Renamed += (_, _) => _reload.Start();
        _watcher.EnableRaisingEvents = true;

        // Only foreground changes, to get a floating overlay back above the taskbar after a click.
        _onForeground = (_, _, _, _, _, _, _) => { foreach (var o in _overlays) if (!o.Embedded) o.Raise(); };
        _hook = SetWinEventHook(3, 3, 0, _onForeground, 0, 0, 0);

        new Thread(Loop) { IsBackground = true }.Start();

        // The settings window signals this when it installs an update.
        _exitWait = ThreadPool.RegisterWaitForSingleObject(_exitSignal, (_, _) => _ui.BeginInvoke(ExitThread), null, -1, true);
        _update.Tick += (_, _) => CheckForUpdate();
        _update.Start();
    }

    public void ShowUpdated() =>
        _icon.ShowBalloonTip(5000, "Taskbar Monitor Lite", $"Successfully updated to version {Updater.Current}.", ToolTipIcon.Info);

    /// <summary>Follows the colour of the real taskbar, not the graphs' theme setting.</summary>
    static Icon TrayIcon()
    {
        var light = new Settings { Theme = ThemeMode.Auto }.IsLight();
        using var stream = Program.Resource(light ? "tray-light.ico" : "tray.ico");
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        var old = _icon.Icon;
        _icon.Icon = TrayIcon();
        old?.Dispose();
    }

    /// <summary>Sampling runs here so a slow counter can never stall the window attached to the taskbar.</summary>
    void Loop()
    {
        while (!_exiting)
        {
            _wake.WaitOne(_settings.PollSeconds * 1000);
            if (_exiting) return;
            try
            {
                _sampler.Sample();
                _ui.BeginInvoke(RenderAll);
            }
            catch (Exception e)
            {
                Log(e);
            }
        }
    }

    /// <summary>Ticks hourly and asks GitHub once a day; all of it off the UI thread.</summary>
    async void CheckForUpdate()
    {
        _update.Interval = (int)TimeSpan.FromHours(1).TotalMilliseconds;
        if (!_settings.AutoUpdate || !Updater.CanInstall || Updater.SettingsOpen || DateTime.UtcNow - _checked < TimeSpan.FromDays(1)) return;
        _checked = DateTime.UtcNow;
        try
        {
            if (await System.Threading.Tasks.Task.Run(Updater.InstallNewer)) ExitThread();
        }
        catch (Exception e) when (Updater.IsExpected(e))
        {
            Log(e);
        }
    }

    void Reload()
    {
        var settings = Settings.Load();
        if (settings.AutoUpdate && _settings is { AutoUpdate: false })
        {
            // just switched on: look soon, not at the next hourly tick
            _checked = default;
            _update.Interval = (int)FirstCheck.TotalMilliseconds;
        }
        var sampler = new Sampler(settings);
        foreach (var o in _overlays) o.Dispose();
        _overlays.Clear();
        var old = _sampler;
        _settings = settings;
        _sampler = sampler;
        old?.Dispose();
        _wake.Set();
    }

    void RenderAll()
    {
        try
        {
            SyncTaskbars();
            var fullscreen = _settings.Embedded ? null : FullscreenMonitor();
            foreach (var o in _overlays)
                o.Render(_sampler, _settings, fullscreen == Screen.FromHandle(o.Taskbar).DeviceName);
        }
        catch (Exception e)
        {
            Log(e);
        }
    }

    public void Redraw(Overlay overlay) => overlay.Render(_sampler, _settings, false);

    public void ShowMenu() => _menu.Show(Cursor.Position);

    public static void OpenTaskManager() => Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });

    static void OpenSettings(string extra) => Process.Start(Program.Launch("--settings " + extra));

    /// <summary>Two cheap FindWindow lookups instead of walking every window on the desktop.</summary>
    void SyncTaskbars()
    {
        var found = new List<(nint window, bool primary)>();
        var main = Overlay.FindWindowEx(0, 0, "Shell_TrayWnd", null);
        if (main != 0) found.Add((main, true));
        for (nint w = 0; (w = Overlay.FindWindowEx(0, w, "Shell_SecondaryTrayWnd", null)) != 0;)
            found.Add((w, false));

        // An embedded window disappears together with its taskbar when Explorer restarts.
        for (int i = _overlays.Count - 1; i >= 0; i--)
            if (!_overlays[i].Alive || !found.Any(f => f.window == _overlays[i].Taskbar))
            {
                _overlays[i].Dispose();
                _overlays.RemoveAt(i);
            }
        foreach (var (window, primary) in found)
            if (!_overlays.Any(o => o.Taskbar == window))
                _overlays.Add(new Overlay(this, window, primary, _settings));
    }

    static string? FullscreenMonitor()
    {
        var window = GetForegroundWindow();
        if (window == 0 || !Overlay.GetWindowRect(window, out var rect)) return null;
        var name = new char[64];
        var cls = new string(name, 0, GetClassName(window, name, name.Length));
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return null;
        var screen = Screen.FromHandle(window);
        return rect.ToRectangle().Contains(screen.Bounds) ? screen.DeviceName : null;
    }

    public static void Log(Exception e)
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "taskbar-monitor-lite.log");
            if (!File.Exists(path) || new FileInfo(path).Length < 100_000)
                File.AppendAllText(path, $"{DateTime.Now:s} {e}{Environment.NewLine}");
        }
        catch (IOException) { }
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _wake.Set();
        _update.Dispose();
        _exitWait.Unregister(null!);
        _exitSignal.Dispose();
        _watcher.Dispose();
        if (_hook != 0) UnhookWinEvent(_hook);
        foreach (var o in _overlays) o.Dispose();
        _overlays.Clear();
        _sampler.Dispose();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        _icon.Dispose();
        base.ExitThreadCore();
    }

    delegate void WinEventProc(nint hook, uint type, nint window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc proc, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint window, char[] name, int max);
}

static class Program
{
    public static string Dll => Path.Combine(AppContext.BaseDirectory, "TaskbarMonitorLite.dll");

    public static Stream Resource(string name) => typeof(Program).Assembly.GetManifestResourceStream(name)!;

    /// <summary>conhost --headless keeps dotnet.exe from opening a console window.</summary>
    public static string HeadlessArguments(string extra) => $"--headless \"{Environment.ProcessPath}\" \"{Dll}\" {extra}".TrimEnd();

    public static ProcessStartInfo Launch(string extra) =>
        new("conhost.exe", HeadlessArguments(extra)) { UseShellExecute = false, CreateNoWindow = true };

    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        bool settings = args.Contains("--settings");
        using var mutex = new Mutex(true, settings ? "TaskbarMonitorLite.Settings" : "TaskbarMonitorLite", out bool first);
        if (!first) return;
        if (settings)
        {
            SettingsWindow.Run(args.Contains("--about"));
            return;
        }
        Application.ThreadException += (_, e) => App.Log(e.Exception);
        var app = new App();
        if (args.Contains("--updated")) app.ShowUpdated(); // setup says so after a successful update
        Application.Run(app);
    }
}
