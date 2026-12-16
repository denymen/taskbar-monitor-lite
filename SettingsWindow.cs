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

    public static void Run()
    {
        var app = new System.Windows.Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml"),
        });
        app.Run(new SettingsWindow());
    }

    SettingsWindow()
    {
        Title = "Taskbar Monitor Lite – beállítások";
        Width = 640;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = _tabs;
        _save.Tick += (_, _) => { _save.Stop(); _s.Save(); };
        Closing += (_, _) => { if (_save.IsEnabled) _s.Save(); };
        Build();
    }

    void Changed()
    {
        _save.Stop();
        _save.Start();
    }

    void Build()
    {
        int tab = Math.Max(0, _tabs.SelectedIndex);
        _tabs.Items.Clear();
        _tabs.Items.Add(Tab("Általános", General()));
        _tabs.Items.Add(Tab("Mérők", Counters()));
        _tabs.Items.Add(Tab("Megjelenés", Appearance()));
        _tabs.Items.Add(Tab("Monitorok", Monitors()));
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
        p.Children.Add(Choice("Név", ["Mindig", "Rámutatásra", "Soha"], (int)c.Title, v => c.Title = (Visibility3)v));
        p.Children.Add(Choice("Aktuális érték", ["Mindig", "Rámutatásra", "Soha"], (int)c.Value, v => c.Value = (Visibility3)v));
        p.Children.Add(ColorRow(c.TwoSeries ? (c.Id == "DISK" ? "Olvasás színe" : "Letöltés színe") : "Szín", c.Color, v => c.Color = v));
        if (c.TwoSeries)
        {
            p.Children.Add(ColorRow(c.Id == "DISK" ? "Írás színe" : "Feltöltés színe", c.Color2, v => c.Color2 = v));
            p.Children.Add(Check("Tükrözött (egyik fel, másik le)", c.Mirrored, v => c.Mirrored = v));
            p.Children.Add(Check("Közös skála", c.SharedScale, v => c.SharedScale = v));
        }
        if (c.Id == "CPU")
            p.Children.Add(Check("Magonkénti oszlopok", c.PerCore, v => c.PerCore = v));
    }

    UIElement Appearance()
    {
        var p = new StackPanel();
        p.Children.Add(Choice("Téma", ["A rendszer szerint", "Sötét", "Világos"], (int)_s.Theme, v => _s.Theme = (ThemeMode)v));
        p.Children.Add(Number("Mérő szélessége", 30, 200, _s.GraphWidth, v => _s.GraphWidth = v));
        p.Children.Add(Number("Térköz", 0, 30, _s.Spacing, v => _s.Spacing = v));
        p.Children.Add(Number("Betűméret", 8, 16, _s.FontSize, v => _s.FontSize = v));
        p.Children.Add(Number("Sarkok lekerekítése", 0, 16, _s.CornerRadius, v => _s.CornerRadius = v));
        p.Children.Add(Number("Háttér fedettsége (%)", 0, 100, _s.CardOpacity, v => _s.CardOpacity = v));
        return p;
    }

    UIElement Monitors()
    {
        var p = new StackPanel();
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

    static TabItem Tab(string header, UIElement content) => new()
    {
        Header = header,
        Content = new ScrollViewer { Content = content, Padding = new Thickness(12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
    };

    static FrameworkElement Row(string label, FrameworkElement control)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = true };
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
            var c = Renderer.Parse(hex);
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)) },
                    new TextBlock { Text = hex, Margin = new Thickness(8, 0, 0, 0) },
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
