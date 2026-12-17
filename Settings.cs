using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace TaskbarMonitorLite;

enum ThemeMode { Auto, Dark, Light }
enum GraphStyle { Area, Line, Bars, Gauge }
enum Visibility3 { Always, Hover, Never }
enum Side { Left, Right }
enum GraphLayout { Single, Stacked, Mirrored }
enum TextPosition { Top, Middle, Bottom }
enum Look { Main, Modern, ModernOled, Classic } // Main: whatever the other tabs say

sealed class CounterSettings
{
    public string Id { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public GraphStyle Style { get; set; } = GraphStyle.Area;
    public Visibility3 Title { get; set; } = Visibility3.Always;
    public Visibility3 Value { get; set; } = Visibility3.Always;
    public string Color { get; set; } = "#3A9BE8";
    public string Color2 { get; set; } = "#F0A030"; // write / upload
    public bool PerCore { get; set; }              // CPU only
    public bool SharedScale { get; set; }          // DISK and NET, mirrored
    public GraphLayout? Layout { get; set; }       // Stacked CPU = one layer per core
    public bool Invert { get; set; }
    public TextPosition TitlePosition { get; set; } = TextPosition.Top;
    public TextPosition ValuePosition { get; set; } = TextPosition.Bottom;
    public bool TitleShadow { get; set; } = true;  // faint ghost while a hover-only text is not hovered
    public bool ValueShadow { get; set; } = true;
    public bool Summary { get; set; } = true;      // false: DISK and NET show both values

    [JsonIgnore] public bool TwoSeries => Id is "DISK" or "NET";
}

sealed class MonitorSettings
{
    public bool Enabled { get; set; } = true;
    public Side Side { get; set; } = Side.Right;
    public int Offset { get; set; }
    public Look Look { get; set; } = Look.Main;
}

sealed class Settings
{
    public int PollSeconds { get; set; } = 1;
    public int HistorySize { get; set; } = 40;
    public int GraphWidth { get; set; } = 64;
    public int Spacing { get; set; } = 4;
    public int FontSize { get; set; } = 11;
    public int TitleFontSize { get; set; } = 11;
    public string TitleFont { get; set; } = "Segoe UI";
    public bool TitleBold { get; set; }
    public string ValueFont { get; set; } = "Segoe UI Semibold";
    public bool ValueBold { get; set; }
    // empty = follow the light/dark theme
    public string TitleColor { get; set; } = "";
    public string TitleShadowColor { get; set; } = "";
    public string ValueColor { get; set; } = "";
    public string ValueShadowColor { get; set; } = "";
    public string CardColor { get; set; } = "";
    public string BarColor { get; set; } = "";
    public bool CurrentBar { get; set; }
    public bool TextOutline { get; set; } = true; // thin contrasting rim, so text reads on any graph
    public bool PixelShift { get; set; }          // OLED: nudge the graphs and titles every few minutes
    public bool TitlesNeedShift { get; set; }     // Modern OLED: without PixelShift, titles show on hover only
    public bool AllMonitors { get; set; }          // show everywhere, ignoring the per-monitor switch
    public int CornerRadius { get; set; } = 6;
    public int CardOpacity { get; set; } = 35; // percent
    public ThemeMode Theme { get; set; } = ThemeMode.Auto;
    public bool Embedded { get; set; } = true;
    public bool ClickThrough { get; set; }
    public bool AutoUpdate { get; set; }          // install new releases without asking
    public List<CounterSettings> Counters { get; set; } = [];
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = [];

    public static readonly string[] Ids = ["CPU", "MEM", "DISK", "NET", "GPU 3D", "GPU MEM"];

    public static string Folder => Environment.GetEnvironmentVariable("TASKBARMONITORLITE_HOME") // for trying things out
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskbarMonitorLite");
    public static string FilePath => Path.Combine(Folder, "settings.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>By <see cref="Displays.Info.Id"/>; a monitor never seen before gets the defaults.</summary>
    public MonitorSettings For(string monitor) => Monitors.GetValueOrDefault(monitor) ?? new MonitorSettings();

    readonly Dictionary<Look, Settings> _looks = [];

    /// <summary>These settings, or a copy with a preset laid over them for one monitor. Copies are made once.</summary>
    public Settings With(Look look)
    {
        if (look == Look.Main) return this;
        if (_looks.TryGetValue(look, out var copy)) return copy;
        copy = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this, Json), Json)!;
        if (look == Look.Modern) copy.ApplyModern();
        else if (look == Look.ModernOled) copy.ApplyModernOled();
        else copy.ApplyClassic();
        // Layout follows the user's own choices on every monitor; a preset only changes the appearance.
        (copy.GraphWidth, copy.Spacing, copy.FontSize, copy.TitleFontSize, copy.CurrentBar, copy.BarColor) =
            (GraphWidth, Spacing, FontSize, TitleFontSize, CurrentBar, BarColor);
        foreach (var c in copy.Counters)
        {
            var main = Counters.Find(x => x.Id == c.Id);
            if (main != null)
            {
                (c.Title, c.TitlePosition, c.Value, c.ValuePosition) = (main.Title, main.TitlePosition, main.Value, main.ValuePosition);
                (c.Color, c.Color2) = (main.Color, main.Color2); // the graph colours are the user's choice too
            }
        }
        return _looks[look] = copy;
    }

    /// <summary>Earlier versions keyed monitors by display name, which does not stay with a monitor.</summary>
    void AdoptDisplayNames()
    {
        foreach (var name in Monitors.Keys.Where(k => k.StartsWith(@"\\.\")).ToList())
        {
            if (System.Windows.Forms.Screen.AllScreens.Any(s => s.DeviceName == name))
                Monitors.TryAdd(Displays.Get(name).Id, Monitors[name]);
            Monitors.Remove(name); // otherwise a new monitor could inherit it
        }
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json)!.Sanitize();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // unreadable: fall back to the defaults
        }
        return Default();
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, FilePath, true); // readers never see a half-written file
    }

    Settings Sanitize()
    {
        PollSeconds = Math.Clamp(PollSeconds, 1, 60);
        HistorySize = Math.Clamp(HistorySize, 10, 300);
        GraphWidth = Math.Clamp(GraphWidth, 30, 200);
        Spacing = Math.Clamp(Spacing, 0, 30);
        FontSize = Math.Clamp(FontSize, 8, 22);
        TitleFontSize = Math.Clamp(TitleFontSize, 8, 22);
        CornerRadius = Math.Clamp(CornerRadius, 0, 16);
        CardOpacity = Math.Clamp(CardOpacity, 0, 100);
        Counters.RemoveAll(c => !Ids.Contains(c.Id));
        foreach (var id in Ids)
            if (!Counters.Any(c => c.Id == id)) Counters.Add(Preset(id));
        foreach (var c in Counters)
            c.Layout ??= c.TwoSeries ? GraphLayout.Mirrored : GraphLayout.Single;
        AdoptDisplayNames();
        return this;
    }

    static CounterSettings Preset(string id) => new()
    {
        Id = id,
        Color = id switch { "CPU" => "#3A9BE8", "MEM" => "#A06CE0", "DISK" => "#3CC08A", "NET" => "#3CB8C8", "GPU 3D" => "#E8704A", _ => "#E05C94" },
    };

    /// <summary>Defaults, taking over what maps from the original program's config.json (which is only read).</summary>
    public static Settings Default()
    {
        var s = new Settings { Counters = Ids.Select(Preset).ToList() };
        var original = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "taskbar-monitor", "config.json");
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(original));
            var root = json.RootElement;
            s.PollSeconds = root.GetProperty("PollTime").GetInt32();
            s.HistorySize = root.GetProperty("HistorySize").GetInt32();
            foreach (var c in root.GetProperty("CounterOptions").EnumerateObject())
            {
                var target = s.Counters.Find(x => x.Id == c.Name);
                if (target == null) continue;
                target.Enabled = c.Value.GetProperty("Enabled").GetBoolean();
                target.Layout = (GraphLayout)c.Value.GetProperty("GraphType").GetInt32(); // same order as the original
            }
            foreach (var m in root.GetProperty("MonitorOptions").EnumerateObject())
                s.Monitors[m.Name] = new MonitorSettings
                {
                    Enabled = m.Value.GetProperty("Enabled").GetBoolean(),
                    Side = m.Value.GetProperty("Position").GetInt32() == 0 ? Side.Left : Side.Right,
                };
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException)
        {
            // no original config, or a different shape: keep the defaults
        }
        return s.Sanitize();
    }

    static string OriginalFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "taskbar-monitor");

    /// <summary>The look of the original program, using its theme.json when that is still there.</summary>
    public void ApplyClassic()
    {
        string title = "#FFFFFFFF", titleShadow = "#FF646464", value = "#C8B9FF46", valueShadow = "#FF646464",
               bar = "#FFB0DEFF", low = "#FF25548E", high = "#FF4190F2";
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(OriginalFolder, "theme.json")));
            var converter = new System.Drawing.ColorConverter();
            string Hex(JsonElement e)
            {
                var c = (System.Drawing.Color)converter.ConvertFromInvariantString(e.GetString()!)!;
                return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
            var root = json.RootElement;
            title = Hex(root.GetProperty("TitleColor"));
            titleShadow = Hex(root.GetProperty("TitleShadowColor"));
            value = Hex(root.GetProperty("TextColor"));
            valueShadow = Hex(root.GetProperty("TextShadowColor"));
            bar = Hex(root.GetProperty("BarColor"));
            low = Hex(root.GetProperty("StackedColors")[0]);
            high = Hex(root.GetProperty("StackedColors")[1]);
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException
                                     or FormatException or ArgumentException or IndexOutOfRangeException or UnauthorizedAccessException)
        {
            // no usable theme file: the original's built-in dark colours
        }

        (Theme, PixelShift, TitlesNeedShift, CardColor) = (ThemeMode.Dark, false, false, "");
        (TitleColor, TitleShadowColor, ValueColor, ValueShadowColor, BarColor) = (title, titleShadow, value, valueShadow, bar);
        (TitleFont, TitleBold, TitleFontSize, ValueFont, ValueBold, FontSize) = ("Arial", true, 9, "Arial", true, 9);
        (CardOpacity, CornerRadius, CurrentBar, GraphWidth, Spacing) = (0, 0, true, Math.Max(HistorySize, 50), 10);
        TextOutline = false; // the original had only its shadow
        foreach (var c in Counters)
        {
            (c.Color, c.Color2, c.Style, c.TitleShadow) = (high, low, GraphStyle.Area, true);
            (c.Title, c.TitlePosition, c.Value, c.ValuePosition) = (Visibility3.Hover, TextPosition.Middle, Visibility3.Always, TextPosition.Top);
        }
        Sanitize();
    }

    /// <summary>Back to the default look, keeping what is measured, where it is shown and in what order.</summary>
    public void ApplyModern()
    {
        var d = new Settings();
        (Theme, GraphWidth, Spacing, CornerRadius, CardOpacity, CurrentBar) = (d.Theme, d.GraphWidth, d.Spacing, d.CornerRadius, d.CardOpacity, d.CurrentBar);
        (PixelShift, TitlesNeedShift, TextOutline) = (d.PixelShift, d.TitlesNeedShift, d.TextOutline);
        (TitleFont, TitleBold, TitleFontSize, ValueFont, ValueBold, FontSize) = (d.TitleFont, d.TitleBold, d.TitleFontSize, d.ValueFont, d.ValueBold, d.FontSize);
        (TitleColor, TitleShadowColor, ValueColor, ValueShadowColor, CardColor, BarColor) = ("", "", "", "", "", "");
        foreach (var c in Counters)
        {
            var look = Preset(c.Id);
            (c.Color, c.Color2, c.Title, c.TitlePosition, c.Value, c.ValuePosition) =
                (look.Color, look.Color2, look.Title, look.TitlePosition, look.Value, look.ValuePosition);
            (c.Style, c.TitleShadow) = (look.Style, look.TitleShadow);
        }
    }

    /// <summary>
    /// The modern look made gentle on OLED: unlit black cards, dim text, few lit pixels, muted colours that
    /// use little green (the fastest wearing subpixel in QD-OLED tests), and pixel shift.
    /// </summary>
    public void ApplyModernOled()
    {
        ApplyModern();
        (Theme, CardColor, CardOpacity, PixelShift, TitlesNeedShift) = (ThemeMode.Dark, "#000000", 100, true, true);
        (TitleColor, ValueColor) = ("#8A8A8A", "#A0A0A0");
        foreach (var c in Counters)
        {
            c.Color = c.Id switch { "CPU" => "#4A6FB0", "MEM" => "#8A5FB0", "DISK" => "#6A64B0", "NET" => "#4A78A8", "GPU 3D" => "#B0584A", _ => "#A84E78" };
            (c.Color2, c.Style, c.TitleShadow) = ("#A8683C", GraphStyle.Line, false); // titles: see TitlesNeedShift
        }
    }

    public bool IsLight()
    {
        if (Theme != ThemeMode.Auto) return Theme == ThemeMode.Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int and > 0;
    }
}
