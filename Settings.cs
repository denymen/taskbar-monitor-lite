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
    public bool AllMonitors { get; set; }          // show everywhere, ignoring the per-monitor switch
    public int CornerRadius { get; set; } = 6;
    public int CardOpacity { get; set; } = 35; // percent
    public ThemeMode Theme { get; set; } = ThemeMode.Auto;
    public bool Embedded { get; set; } = true;
    public bool ClickThrough { get; set; }
    public List<CounterSettings> Counters { get; set; } = [];
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = [];

    public static readonly string[] Ids = ["CPU", "MEM", "DISK", "NET", "GPU 3D", "GPU MEM"];

    public static string Folder => Environment.GetEnvironmentVariable("TASKBARMONITORLITE_HOME") // for trying things out
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskbarMonitorLite");
    public static string FilePath => Path.Combine(Folder, "settings.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public MonitorSettings For(string monitor) => Monitors.GetValueOrDefault(monitor) ?? new MonitorSettings();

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

        Theme = ThemeMode.Dark;
        (TitleColor, TitleShadowColor, ValueColor, ValueShadowColor, BarColor) = (title, titleShadow, value, valueShadow, bar);
        (TitleFont, TitleBold, TitleFontSize, ValueFont, ValueBold, FontSize) = ("Arial", true, 9, "Arial", true, 9);
        (CardOpacity, CornerRadius, CurrentBar, GraphWidth, Spacing) = (0, 0, true, Math.Max(HistorySize, 50), 10);
        foreach (var c in Counters)
        {
            (c.Color, c.Color2, c.Style) = (high, low, GraphStyle.Area);
            (c.Title, c.TitlePosition, c.Value, c.ValuePosition) = (Visibility3.Hover, TextPosition.Middle, Visibility3.Always, TextPosition.Top);
        }
        Sanitize();
    }

    /// <summary>Back to the default look, keeping what is measured, where it is shown and in what order.</summary>
    public void ApplyModern()
    {
        var d = new Settings();
        (Theme, GraphWidth, Spacing, CornerRadius, CardOpacity, CurrentBar) = (d.Theme, d.GraphWidth, d.Spacing, d.CornerRadius, d.CardOpacity, d.CurrentBar);
        (TitleFont, TitleBold, TitleFontSize, ValueFont, ValueBold, FontSize) = (d.TitleFont, d.TitleBold, d.TitleFontSize, d.ValueFont, d.ValueBold, d.FontSize);
        (TitleColor, TitleShadowColor, ValueColor, ValueShadowColor, CardColor, BarColor) = ("", "", "", "", "", "");
        foreach (var c in Counters)
        {
            var look = Preset(c.Id);
            (c.Color, c.Color2, c.Title, c.TitlePosition, c.Value, c.ValuePosition) =
                (look.Color, look.Color2, look.Title, look.TitlePosition, look.Value, look.ValuePosition);
        }
    }

    public bool IsLight()
    {
        if (Theme != ThemeMode.Auto) return Theme == ThemeMode.Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int and > 0;
    }
}
