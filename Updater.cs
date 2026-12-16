using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace TaskbarMonitorLite;

/// <summary>The latest GitHub release. Url and Sha256 are empty when it has no verifiable setup program.</summary>
sealed record Release(Version Version, string Url, string Sha256);

/// <summary>Downloads a release's setup program and runs it silently. Used by the monitor and the settings window.</summary>
static class Updater
{
    const string LatestUrl = "https://api.github.com/repos/denymen/taskbar-monitor-lite/releases/latest";

    public static Version Current { get; } = new(typeof(Updater).Assembly.GetName().Version!.ToString(3));

    /// <summary>Only an installed copy can be updated; a build in bin\ would just get a second copy.</summary>
    public static bool CanInstall => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    /// <summary>Set by whoever starts an update; the running monitor exits so its DLL can be replaced.</summary>
    public static EventWaitHandle ExitSignal() => new(false, EventResetMode.AutoReset, "TaskbarMonitorLite.Exit");

    static HttpClient Client()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("taskbar-monitor-lite");
        return http;
    }

    public static Release Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var version = Version.Parse(root.GetProperty("tag_name").GetString()!.TrimStart('v'));
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (!asset.GetProperty("name").GetString()!.EndsWith("-setup.exe")) continue;
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            if (!digest.StartsWith("sha256:")) break;
            return new Release(version, asset.GetProperty("browser_download_url").GetString()!, digest[7..]);
        }
        return new Release(version, "", "");
    }

    /// <summary>Null when nothing has been released yet.</summary>
    public static async System.Threading.Tasks.Task<Release?> Latest()
    {
        using var http = Client();
        using var reply = await http.GetAsync(LatestUrl);
        if (reply.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        reply.EnsureSuccessStatusCode();
        return Parse(await reply.Content.ReadAsStringAsync());
    }

    public static async System.Threading.Tasks.Task<string> Download(Release release)
    {
        if (release.Url.Length == 0) throw new InvalidDataException("The release has no verifiable setup program.");
        using var http = Client();
        var bytes = await http.GetByteArrayAsync(release.Url);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The download does not match the release's checksum.");
        var path = Path.Combine(Path.GetTempPath(), $"TaskbarMonitorLite-{release.Version}-setup.exe");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    /// <summary>Setup waits for this program to exit, and starts the monitor again even if it fails.</summary>
    public static void Install(string setup)
    {
        var folder = AppContext.BaseDirectory.TrimEnd('\\');
        // !autostart: an update must not turn "Start with Windows" back on.
        Process.Start(new ProcessStartInfo(setup, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /MERGETASKS=!autostart \"/UPDATE={folder}\"")
        {
            UseShellExecute = false,
        })?.Dispose();
    }

    /// <summary>The network, the disk or the release being wrong: report it and keep the current version.</summary>
    public static bool IsExpected(Exception e) => e is HttpRequestException or System.Threading.Tasks.TaskCanceledException
        or JsonException or IOException or InvalidDataException or UnauthorizedAccessException or FormatException
        or KeyNotFoundException or System.ComponentModel.Win32Exception;

    /// <summary>
    /// The unattended path. A version is tried only once, so a setup that keeps failing cannot restart the monitor
    /// over and over. True when setup has started and the monitor should exit.
    /// </summary>
    public static async System.Threading.Tasks.Task<bool> InstallNewer()
    {
        if (await Latest() is not { } latest || latest.Version <= Current) return false;
        var attempted = Path.Combine(Settings.Folder, "update-attempt.txt");
        if (File.Exists(attempted) && File.ReadAllText(attempted) == latest.Version.ToString()) return false;
        var setup = await Download(latest);
        // The settings window may have been opened meanwhile; try again later.
        if (SettingsOpen) return false;
        File.WriteAllText(attempted, latest.Version.ToString());
        Install(setup);
        return true;
    }

    public static bool SettingsOpen
    {
        get
        {
            if (!Mutex.TryOpenExisting("TaskbarMonitorLite.Settings", out var mutex)) return false;
            mutex.Dispose();
            return true;
        }
    }
}
