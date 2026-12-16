using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace TaskbarMonitorLite;

/// <summary>WPF with the built-in Fluent theme. Runs in its own process; every change is saved and applied live.</summary>
sealed class SettingsWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "taskbar-monitor-lite";

    Settings _s = Settings.Load();
    readonly TabControl _tabs = new() { Margin = new Thickness(12) };
    readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(300) };
    int _selected;

    readonly Settings _opened = Settings.Load();
    readonly System.Windows.Controls.Image _preview = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center };
    readonly DispatcherTimer _sampling = new();
    Sampler? _sampler;
    string _samplerKey = "";
    int _hovered = -1;

    public static void Run(bool about)
    {
        var app = new System.Windows.Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml"),
        });
        var window = new SettingsWindow();
        if (about) window._tabs.SelectedIndex = window._tabs.Items.Count - 1;
        app.Run(window);
    }

    SettingsWindow()
    {
        Title = "Taskbar Monitor Lite – beállítások";
        Width = 720;
        Height = 820;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var frame = new Border
        {
            Background = new SolidColorBrush(_s.IsLight() ? Color.FromRgb(225, 225, 228) : Color.FromRgb(16, 16, 18)),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(8), Margin = new Thickness(12, 12, 12, 0),
            Child = new ScrollViewer { Content = _preview, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled },
        };
        var root = new DockPanel();
        DockPanel.SetDock(frame, Dock.Top);
        root.Children.Add(frame);
        root.Children.Add(_tabs);
        Content = root;
        _preview.MouseMove += (_, e) =>
        {
            // GetPosition is in DIPs, the same unit as the settings' sizes.
            int card = (int)(e.GetPosition(_preview).X / (_s.GraphWidth + _s.Spacing));
            if (card != _hovered) { _hovered = card; Draw(); }
        };
        _preview.MouseLeave += (_, _) => { _hovered = -1; Draw(); };
        _sampling.Tick += (_, _) => { _sampler?.Sample(); Draw(); };
        _save.Tick += (_, _) => { _save.Stop(); _s.Save(); };
        Closing += (_, _) => { _sampling.Stop(); if (_save.IsEnabled) _s.Save(); };
        Build();
        Loaded += (_, _) => { Restart(); _sampling.Start(); };
    }

    void Changed()
    {
        _save.Stop();
        _save.Start();
        if (IsLoaded) Restart();
    }

    /// <summary>The preview needs a new sampler only when what is sampled changes; looks just redraw.</summary>
    void Restart()
    {
        var key = $"{_s.PollSeconds}|{_s.HistorySize}|" + string.Join(",", _s.Counters.Select(c => $"{c.Id}{c.Enabled}{c.PerCore}{c.Layout}"));
        if (key != _samplerKey)
        {
            _samplerKey = key;
            _sampler?.Dispose();
            _sampler = new Sampler(_s);
            _sampling.Interval = TimeSpan.FromSeconds(_s.PollSeconds);
        }
        else
        {
            // same data: hand the new per-counter looks to the running sampler
            foreach (var m in _sampler!.Metrics) m.Options = _s.Counters.Find(c => c.Id == m.Options.Id)!;
        }
        Draw();
    }

    void Draw()
    {
        if (_sampler is null) return;
        float scale = (float)VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width = Math.Max(1, Renderer.Width(_s, _sampler.Metrics.Count, scale));
        using var bitmap = new System.Drawing.Bitmap(width, (int)(48 * scale), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        lock (_sampler) Renderer.Draw(bitmap, _sampler, _s, scale, _hovered);
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        _preview.Source = System.Windows.Media.Imaging.BitmapSource.Create(bitmap.Width, bitmap.Height, 96 * scale, 96 * scale,
            PixelFormats.Pbgra32, null, data.Scan0, data.Stride * data.Height, data.Stride);
        bitmap.UnlockBits(data);
    }

    void Build()
    {
        int tab = Math.Max(0, _tabs.SelectedIndex);
        _tabs.Items.Clear();
        _tabs.Items.Add(Tab("Általános", General()));
        _tabs.Items.Add(Tab("Mérők", Counters()));
        _tabs.Items.Add(Tab("Megjelenés", Appearance()));
        _tabs.Items.Add(Tab("Monitorok", Monitors()));
        _tabs.Items.Add(Tab("Névjegy", About()));
        _tabs.SelectedIndex = tab;
    }

    UIElement General()
    {
        var p = new StackPanel();
        p.Children.Add(Number("Frissítés (másodperc)", 1, 10, _s.PollSeconds, v => _s.PollSeconds = v));
        p.Children.Add(Number("Előzmény hossza (minta)", 10, 300, _s.HistorySize, v => _s.HistorySize = v));
        p.Children.Add(Check("Tálcába ágyazva (kikapcsolva: lebegő ablak a tálca fölött)", _s.Embedded, v => _s.Embedded = v));
        p.Children.Add(Check("Kattintás átengedése (nincs rámutatás és jobb gombos menü)", _s.ClickThrough, v => _s.ClickThrough = v));

        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        p.Children.Add(Check("Indítás a Windows-zal", run?.GetValue(RunName) != null, on =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) key.SetValue(RunName, "conhost.exe " + Program.HeadlessArguments(""));
            else key.DeleteValue(RunName, false);
        }));

        p.Children.Add(Button("A megnyitás óta végzett módosítások visszavonása", () =>
        {
            _opened.Save();
            _s = Settings.Load();
            Changed();
            Build();
        }));
        p.Children.Add(Button("Alapértékek visszaállítása", () =>
        {
            _s = Settings.Default();
            Changed();
            Build();
        }));
        return p;
    }

    UIElement Counters()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        var left = new StackPanel();
        var list = new ListBox();
        foreach (var c in _s.Counters) list.Items.Add(c.Enabled ? c.Id : c.Id + "  (ki)");
        var detail = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            _selected = list.SelectedIndex;
            Detail(detail, _s.Counters[_selected]);
        };

        void Move(int by)
        {
            int to = _selected + by;
            if (to < 0 || to >= _s.Counters.Count) return;
            (_s.Counters[_selected], _s.Counters[to]) = (_s.Counters[to], _s.Counters[_selected]);
            _selected = to;
            Changed();
            Build();
        }

        left.Children.Add(list);
        left.Children.Add(Button("Előrébb", () => Move(-1)));
        left.Children.Add(Button("Hátrébb", () => Move(1)));
        Grid.SetColumn(detail, 1);
        grid.Children.Add(left);
        grid.Children.Add(detail);
        list.SelectedIndex = Math.Clamp(_selected, 0, _s.Counters.Count - 1);
        return grid;
    }

    void Detail(StackPanel p, CounterSettings c)
    {
        p.Children.Clear();
        p.Children.Add(Check("Bekapcsolva", c.Enabled, v => { c.Enabled = v; }));
        p.Children.Add(Choice("Grafikon", ["Terület", "Vonal", "Oszlopok", "Csík"], (int)c.Style, v => c.Style = (GraphStyle)v));
        if (c.TwoSeries)
            p.Children.Add(Choice("Elrendezés", ["Összesített", "Halmozott", "Tükrözött"], (int)c.Layout!, v => c.Layout = (GraphLayout)v));
        if (c.Id == "CPU")
            p.Children.Add(Choice("Elrendezés", ["Összesített", "Halmozott (magonként)"], Math.Min(1, (int)c.Layout!), v => c.Layout = (GraphLayout)v));
        p.Children.Add(Check("Fordított sorrend", c.Invert, v => c.Invert = v));

        string[] when = ["Mindig", "Rámutatásra", "Soha"], where = ["Fent", "Középen", "Lent"];
        p.Children.Add(Heading("Név"));
        p.Children.Add(Choice("Megjelenik", when, (int)c.Title, v => c.Title = (Visibility3)v));
        p.Children.Add(Choice("Helye", where, (int)c.TitlePosition, v => c.TitlePosition = (TextPosition)v));
        p.Children.Add(Check("Halvány árnyék rámutatás előtt", c.TitleShadow, v => c.TitleShadow = v));
        p.Children.Add(Heading("Aktuális érték"));
        p.Children.Add(Choice("Megjelenik", when, (int)c.Value, v => c.Value = (Visibility3)v));
        p.Children.Add(Choice("Helye", where, (int)c.ValuePosition, v => c.ValuePosition = (TextPosition)v));
        p.Children.Add(Check("Halvány árnyék rámutatás előtt", c.ValueShadow, v => c.ValueShadow = v));
        if (c.TwoSeries)
            p.Children.Add(Check("Összesített érték (kikapcsolva: mindkettő külön)", c.Summary, v => c.Summary = v));
        p.Children.Add(Heading("Színek"));
        p.Children.Add(ColorRow(c.TwoSeries ? (c.Id == "DISK" ? "Olvasás színe" : "Letöltés színe") : "Szín", c.Color, v => c.Color = v));
        if (c.TwoSeries)
        {
            p.Children.Add(ColorRow(c.Id == "DISK" ? "Írás színe" : "Feltöltés színe", c.Color2, v => c.Color2 = v));
            p.Children.Add(Check("Közös skála (tükrözött elrendezésnél)", c.SharedScale, v => c.SharedScale = v));
        }
        if (c.Id == "CPU")
        {
            p.Children.Add(ColorRow("Második szín (halmozott)", c.Color2, v => c.Color2 = v));
            p.Children.Add(Check("Pillanatnyi oszlopok magonként (előzmény helyett)", c.PerCore, v => c.PerCore = v));
        }
        p.Children.Add(Button("Név és érték beállításainak átvitele a többi mérőre", () =>
        {
            foreach (var other in _s.Counters)
                (other.Title, other.TitlePosition, other.TitleShadow, other.Value, other.ValuePosition, other.ValueShadow, other.Summary) =
                    (c.Title, c.TitlePosition, c.TitleShadow, c.Value, c.ValuePosition, c.ValueShadow, c.Summary);
            Changed();
        }));
    }

    UIElement Appearance()
    {
        var p = new StackPanel();
        p.Children.Add(Choice("Téma", ["A rendszer szerint", "Sötét", "Világos"], (int)_s.Theme, v => _s.Theme = (ThemeMode)v));
        p.Children.Add(Number("Mérő szélessége", 30, 200, _s.GraphWidth, v => _s.GraphWidth = v));
        p.Children.Add(Number("Térköz", 0, 30, _s.Spacing, v => _s.Spacing = v));
        p.Children.Add(Number("Sarkok lekerekítése", 0, 16, _s.CornerRadius, v => _s.CornerRadius = v));
        p.Children.Add(Number("Háttér fedettsége (%)", 0, 100, _s.CardOpacity, v => _s.CardOpacity = v));
        p.Children.Add(Check("Aktuális érték sávja a mérő jobb szélén", _s.CurrentBar, v => _s.CurrentBar = v));

        p.Children.Add(Heading("Betűk"));
        p.Children.Add(FontRow("Név betűtípusa", _s.TitleFont, _s.TitleFontSize, _s.TitleBold, (f, size, bold) => (_s.TitleFont, _s.TitleFontSize, _s.TitleBold) = (f, size, bold)));
        p.Children.Add(FontRow("Érték betűtípusa", _s.ValueFont, _s.FontSize, _s.ValueBold, (f, size, bold) => (_s.ValueFont, _s.FontSize, _s.ValueBold) = (f, size, bold)));

        p.Children.Add(Heading("Egyedi színek (alapból a témát követik)"));
        p.Children.Add(ThemeColor("Név", _s.TitleColor, v => _s.TitleColor = v));
        p.Children.Add(ThemeColor("Név árnyéka", _s.TitleShadowColor, v => _s.TitleShadowColor = v));
        p.Children.Add(ThemeColor("Érték", _s.ValueColor, v => _s.ValueColor = v));
        p.Children.Add(ThemeColor("Érték árnyéka", _s.ValueShadowColor, v => _s.ValueShadowColor = v));
        p.Children.Add(ThemeColor("Háttér", _s.CardColor, v => _s.CardColor = v));
        p.Children.Add(ThemeColor("Aktuális érték sávja", _s.BarColor, v => _s.BarColor = v));

        p.Children.Add(Heading("Kész stílusok"));
        p.Children.Add(Button("Klasszikus (mint a régi program)", () => { _s.ApplyClassic(); Changed(); Build(); }));
        p.Children.Add(Button("Modern (alapértelmezett)", () =>
        {
            _s.ApplyModern();
            Changed();
            Build();
        }));
        return p;
    }

    UIElement Monitors()
    {
        var p = new StackPanel();
        p.Children.Add(Check("Megjelenítés minden tálcán", _s.AllMonitors, v => _s.AllMonitors = v));
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var name = screen.DeviceName;
            if (!_s.Monitors.TryGetValue(name, out var m)) m = _s.Monitors[name] = new MonitorSettings();
            p.Children.Add(new TextBlock
            {
                Text = $"{name.TrimStart('\\', '.')} – {screen.Bounds.Width}×{screen.Bounds.Height}{(screen.Primary ? " (elsődleges)" : "")}",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 12, 0, 4),
            });
            p.Children.Add(Check("Megjelenítés ezen a tálcán", m.Enabled, v => m.Enabled = v));
            p.Children.Add(Choice("Oldal", ["Bal", "Jobb"], (int)m.Side, v => m.Side = (Side)v));
            p.Children.Add(Number("Eltolás a széltől (képpont)", 0, 2000, m.Offset, v => m.Offset = v));
        }
        return p;
    }

    UIElement About()
    {
        const string repo = "https://github.com/denymen/taskbar-monitor-lite";
        var p = new StackPanel();
        var version = typeof(SettingsWindow).Assembly.GetName().Version!.ToString(3);
        p.Children.Add(Heading($"Taskbar Monitor Lite {version}"));
        p.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Az eredeti taskbar-monitor (Leandro Lugarinho) ihlette. GPL-3.0." });
        p.Children.Add(Button("Saját GitHub-oldal", () => Open(repo)));
        p.Children.Add(Button("Az eredeti program oldala", () => Open("https://github.com/leandrosa81/taskbar-monitor")));
        var result = new TextBlock { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        p.Children.Add(Button("Frissítés keresése", async () =>
        {
            result.Text = "Keresés…";
            try
            {
                using var http = new System.Net.Http.HttpClient();
                http.DefaultRequestHeaders.UserAgent.ParseAdd("taskbar-monitor-lite");
                using var reply = await http.GetAsync("https://api.github.com/repos/denymen/taskbar-monitor-lite/releases/latest");
                if (reply.StatusCode == System.Net.HttpStatusCode.NotFound) { result.Text = "Még nincs kiadott verzió."; return; }
                reply.EnsureSuccessStatusCode();
                using var json = System.Text.Json.JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
                result.Text = $"Legújabb kiadás: {json.RootElement.GetProperty("tag_name").GetString()} (telepítve: {version})";
            }
            catch (Exception e) when (e is System.Net.Http.HttpRequestException or System.Threading.Tasks.TaskCanceledException or System.Text.Json.JsonException)
            {
                result.Text = "Nem sikerült: " + e.Message;
            }
        }));
        p.Children.Add(result);
        return p;
    }

    static void Open(string url) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });

    static FrameworkElement Heading(string text) => new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4) };

    FrameworkElement FontRow(string label, string family, int size, bool bold, Action<string, int, bool> set)
    {
        string Describe() => $"{family}, {size} px{(bold ? ", félkövér" : "")}";
        var button = new System.Windows.Controls.Button { Content = Describe() };
        button.Click += (_, _) =>
        {
            using var dialog = new Forms.FontDialog
            {
                Font = new System.Drawing.Font(family, size * 0.75f, bold ? System.Drawing.FontStyle.Bold : System.Drawing.FontStyle.Regular),
                ShowEffects = false, MinSize = 6, MaxSize = 16,
            };
            if (dialog.ShowDialog() != Forms.DialogResult.OK) return;
            (family, size, bold) = (dialog.Font.FontFamily.Name, (int)Math.Round(dialog.Font.SizeInPoints / 0.75f), dialog.Font.Bold);
            set(family, size, bold);
            button.Content = Describe();
            Changed();
        };
        return Row(label, button);
    }

    FrameworkElement ThemeColor(string label, string value, Action<string> set)
    {
        var panel = new DockPanel();
        var clear = new System.Windows.Controls.Button { Content = "Téma szerint", Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(clear, Dock.Right);
        panel.Children.Add(clear);
        panel.Children.Add(ColorRow("", value, set));
        clear.Click += (_, _) => { set(""); Changed(); Build(); };
        return Row(label, panel);
    }

    static TabItem Tab(string header, UIElement content) => new()
    {
        Header = header,
        Content = new ScrollViewer { Content = content, Padding = new Thickness(12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
    };

    static FrameworkElement Row(string label, FrameworkElement control)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = true };
        if (label.Length == 0) { row.Margin = new Thickness(0); row.Children.Add(control); return row; }
        var text = new TextBlock { Text = label, Width = 180, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }

    FrameworkElement Check(string label, bool value, Action<bool> set)
    {
        var box = new CheckBox
        {
            Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
            IsChecked = value,
            Margin = new Thickness(0, 2, 0, 2),
        };
        box.Click += (_, _) => { set(box.IsChecked == true); Changed(); };
        return box;
    }

    FrameworkElement Choice(string label, string[] items, int value, Action<int> set)
    {
        var box = new ComboBox { ItemsSource = items, SelectedIndex = value };
        box.SelectionChanged += (_, _) => { set(box.SelectedIndex); Changed(); };
        return Row(label, box);
    }

    FrameworkElement Number(string label, int min, int max, int value, Action<int> set)
    {
        var shown = new TextBlock { Text = value.ToString(), Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, IsSnapToTickEnabled = true, TickFrequency = 1 };
        slider.ValueChanged += (_, e) => { shown.Text = ((int)e.NewValue).ToString(); set((int)e.NewValue); Changed(); };
        var panel = new DockPanel();
        DockPanel.SetDock(shown, Dock.Right);
        panel.Children.Add(shown);
        panel.Children.Add(slider);
        return Row(label, panel);
    }

    FrameworkElement ColorRow(string label, string value, Action<string> set)
    {
        var button = new System.Windows.Controls.Button { Content = value, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 120 };
        void Paint(string hex)
        {
            var c = hex.Length == 0 ? System.Drawing.Color.Transparent : Renderer.Parse(hex);
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)) },
                    new TextBlock { Text = hex.Length == 0 ? "a téma szerint" : hex, Margin = new Thickness(8, 0, 0, 0) },
                },
            };
        }
        Paint(value);
        var current = value;
        button.Click += (_, _) =>
        {
            using var dialog = new Forms.ColorDialog { Color = Renderer.Parse(current), FullOpen = true };
            if (dialog.ShowDialog() != Forms.DialogResult.OK) return;
            current = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            set(current);
            Paint(current);
            Changed();
        };
        return Row(label, button);
    }

    static FrameworkElement Button(string label, Action click)
    {
        var button = new System.Windows.Controls.Button { Content = label, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => click();
        return button;
    }
}
