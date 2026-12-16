using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TaskbarMonitorLite;

/// <summary>
/// Identifies the physical monitor behind a Windows display name. "\\.\DISPLAY5" is handed out anew as monitors
/// come and go; the model and serial number in the monitor's EDID stay with the monitor.
/// </summary>
static class Displays
{
    public sealed record Info(string Id, string Name);

    static readonly Dictionary<string, Info> Cache = [];

    static Displays() => SystemEvents.DisplaySettingsChanged += (_, _) => Forget();

    public static void Forget()
    {
        lock (Cache) Cache.Clear();
    }

    public static Info Get(string deviceName)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(deviceName, out var info)) Cache[deviceName] = info = Read(deviceName);
            return info;
        }
    }

    static Info Read(string deviceName)
    {
        var fallback = new Info("port:" + deviceName, "");
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        if (!EnumDisplayDevices(deviceName, 0, ref device, 1)) return fallback; // 1: ask for the device path
        var path = device.Id.Split('#'); // \\?\DISPLAY#<model>#<connection>#{class}
        if (path.Length < 3) return fallback;

        string model = path[1], connection = path[2], name = "", serial = "";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{model}\{connection}\Device Parameters");
            if (key?.GetValue("EDID") is byte[] { Length: >= 128 } edid)
            {
                for (int at = 54; at <= 108; at += 18) // the four descriptor blocks
                {
                    if (edid[at] != 0 || edid[at + 1] != 0) continue;
                    var text = System.Text.Encoding.ASCII.GetString(edid, at + 5, 13).Split('\n')[0].Trim();
                    if (edid[at + 3] == 0xFC) name = text;
                    if (edid[at + 3] == 0xFF) serial = text;
                }
                uint number = BitConverter.ToUInt32(edid, 12);
                if (serial.Length == 0 && number != 0) serial = number.ToString();
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // no EDID: the connection has to do
        }
        // Without a serial number, the same model on another connector counts as another monitor.
        return new Info(model + ":" + (serial.Length > 0 ? serial : connection), name);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);
}
