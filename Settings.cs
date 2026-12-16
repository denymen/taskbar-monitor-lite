using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace TaskbarMonitorLite;

enum ThemeMode { Auto, Dark, Light }
enum GraphStyle { Area, Line, Bars, Gauge }
enum Visibility3 { Always, Hover, Never }
enum Side { Left, Right }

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
    public bool SharedScale { get; set; }          // DISK and NET
    public bool Mirrored { get; set; } = true;     // DISK and NET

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
    public int CornerRadius { get; set; } = 6;
    public int CardOpacity { get; set; } = 35; // percent
    public ThemeMode Theme { get; set; } = ThemeMode.Auto;
    public bool Embedded { get; set; } = true;
    public bool ClickThrough { get; set; }
    public List<CounterSettings> Counters { get; set; } = [];
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = [];

    public static readonly string[] Ids = ["CPU", "MEM", "DISK", "NET", "GPU 3D", "GPU MEM"];

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskbarMonitorLite");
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
        FontSize = Math.Clamp(FontSize, 8, 16);
        CornerRadius = Math.Clamp(CornerRadius, 0, 16);
        CardOpacity = Math.Clamp(CardOpacity, 0, 100);
        Counters.RemoveAll(c => !Ids.Contains(c.Id));
        foreach (var id in Ids)
            if (!Counters.Any(c => c.Id == id)) Counters.Add(Preset(id));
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
            foreach (var c in root.GetProperty("CounterOptions").EnumerateObject())
            {
                var target = s.Counters.Find(x => x.Id == c.Name);
                if (target == null) continue;
                target.Enabled = c.Value.GetProperty("Enabled").GetBoolean();
                if (c.Name == "CPU") target.PerCore = c.Value.GetProperty("GraphType").GetInt32() == 1;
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

    public bool IsLight()
    {
        if (Theme != ThemeMode.Auto) return Theme == ThemeMode.Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int and > 0;
    }
}
