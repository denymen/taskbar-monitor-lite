using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TaskbarMonitorLite;

/// <summary>Fixed-size ring buffer: no per-sample allocation, resizing is immediate.</summary>
sealed class History(int size)
{
    readonly float[] _data = new float[size];
    int _next;
    public int Count { get; private set; }
    public float this[int i] => _data[(_next - Count + i + _data.Length) % _data.Length];
    public float Last => Count == 0 ? 0 : this[Count - 1];

    public void Add(float v)
    {
        _data[_next] = v;
        _next = (_next + 1) % _data.Length;
        if (Count < _data.Length) Count++;
    }

    public float Max()
    {
        float m = 0;
        for (int i = 0; i < Count; i++) m = Math.Max(m, this[i]);
        return m;
    }
}

/// <summary>One PDH query. Wildcard counters pick up new instances on every collect, so they are never re-added.</summary>
sealed unsafe class PdhQuery : IDisposable
{
    const uint FmtDouble = 0x200, MoreData = 0x800007D2;

    [StructLayout(LayoutKind.Sequential)]
    struct Item { public char* Name; public uint Status; public double Value; }

    public delegate void Visitor(ReadOnlySpan<char> instance, double value);

    nint _query;
    byte* _buffer;
    uint _capacity;

    public PdhQuery()
    {
        if (PdhOpenQueryW(null, 0, out _query) != 0) throw new InvalidOperationException("PdhOpenQuery failed");
    }

    public nint Add(string path) => PdhAddEnglishCounterW(_query, path, 0, out var h) == 0 ? h : 0;

    public void Collect() => PdhCollectQueryData(_query);

    public void Read(nint counter, Visitor visit)
    {
        if (counter == 0) return;
        uint size = _capacity, count = 0;
        uint status = PdhGetFormattedCounterArrayW(counter, FmtDouble, ref size, out count, _buffer);
        if (status == MoreData)
        {
            _capacity = size + size / 4;
            _buffer = (byte*)NativeMemory.Realloc(_buffer, _capacity);
            size = _capacity;
            status = PdhGetFormattedCounterArrayW(counter, FmtDouble, ref size, out count, _buffer);
        }
        if (status != 0) return;
        var items = (Item*)_buffer;
        for (int i = 0; i < count; i++)
            if (items[i].Status is 0 or 1) // valid or new data
                visit(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(items[i].Name), items[i].Value);
    }

    public float Sum(nint counter)
    {
        double total = 0;
        Read(counter, (_, v) => total += v);
        return (float)total;
    }

    public void Dispose()
    {
        if (_query != 0) PdhCloseQuery(_query);
        _query = 0;
        NativeMemory.Free(_buffer);
        _buffer = null;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint size, out uint count, byte* buffer);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
}

/// <summary>Reads only the enabled metrics. The costly GPU wildcard has its own query and a slower rate.
/// Sample() runs on a background thread; readers of Metrics must lock the sampler.</summary>
sealed class Sampler : IDisposable
{
    public sealed class Metric
    {
        public required CounterSettings Options;
        public required History[] Series;
        public readonly SortedDictionary<string, History> Cores = new(StringComparer.Ordinal);
        public string Label = "";
        public string[] Values = ["", ""]; // the two series of DISK and NET
        public float FixedMax; // 0 = auto scale
        public string Text = "";
        public string Detail = "";
    }

    public List<Metric> Metrics { get; } = [];

    readonly PdhQuery _fast = new();
    readonly PdhQuery _gpu = new();
    readonly nint _cpu, _cores, _diskR, _diskW, _netR, _netW, _gpuEngine, _gpuMemory;
    readonly Dictionary<string, double> _engines = [];
    readonly int _gpuEvery;
    int _tick;
    float _gpuValue, _gpuMemValue;
    readonly int _historySize;
    string _busiest = "3D";
    bool _disposed;

    public Sampler(Settings settings)
    {
        _gpuEvery = Math.Max(1, (int)Math.Ceiling(3.0 / settings.PollSeconds));
        _historySize = settings.HistorySize;
        foreach (var options in settings.Counters.Where(c => c.Enabled))
        {
            var m = new Metric { Label = options.Id, Options = options, Series = new History[options.TwoSeries ? 2 : 1] };
            for (int i = 0; i < m.Series.Length; i++) m.Series[i] = new History(settings.HistorySize);
            switch (options.Id)
            {
                case "CPU":
                    _cpu = _fast.Add(@"\Processor Information(_Total)\% Processor Utility");
                    if (options.PerCore || options.Layout == GraphLayout.Stacked) _cores = _fast.Add(@"\Processor Information(*)\% Processor Utility");
                    m.FixedMax = 100;
                    break;
                case "MEM":
                    m.FixedMax = Memory().total;
                    break;
                case "DISK":
                    _diskR = _fast.Add(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
                    _diskW = _fast.Add(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
                    break;
                case "NET":
                    _netR = _fast.Add(@"\Network Interface(*)\Bytes Received/sec");
                    _netW = _fast.Add(@"\Network Interface(*)\Bytes Sent/sec");
                    break;
                case "GPU 3D":
                    _gpuEngine = _gpu.Add(@"\GPU Engine(*)\Utilization Percentage");
                    m.FixedMax = 100;
                    break;
                case "GPU MEM":
                    _gpuMemory = _gpu.Add(@"\GPU Adapter Memory(*)\Dedicated Usage");
                    m.FixedMax = Math.Max(1, DedicatedGpuGigabytes());
                    break;
            }
            Metrics.Add(m);
        }
        _fast.Collect(); // rate counters need two samples
        _gpu.Collect();
    }

    public void Sample()
    {
        lock (_fast)
        {
            if (_disposed) return;
            // The slow collects happen outside the lock the drawing code takes.
            _fast.Collect();
            if ((_gpuEngine != 0 || _gpuMemory != 0) && _tick++ % _gpuEvery == 0)
            {
                _gpu.Collect();
                _gpuValue = BusiestEngine();
                _gpuMemValue = _gpu.Sum(_gpuMemory) / (1 << 30);
            }
            lock (this) Store();
        }
    }

    void Store()
    {
        foreach (var m in Metrics)
        {
            switch (m.Options.Id)
            {
                case "CPU":
                    var utility = _fast.Sum(_cpu); // turbo can push this past 100
                    m.Series[0].Add(Math.Min(100, utility));
                    m.Text = utility > 100 ? $"100% +{utility - 100:0}" : $"{utility:0}%";
                    _fast.Read(_cores, (name, v) =>
                    {
                        if (name.EndsWith("_Total")) return;
                        var id = name.ToString().PadLeft(8);
                        if (!m.Cores.TryGetValue(id, out var history)) m.Cores[id] = history = new History(_historySize);
                        history.Add((float)Math.Min(100, v));
                    });
                    break;
                case "MEM":
                    var (used, total) = Memory();
                    m.Series[0].Add(used);
                    m.Text = $"{used:0.0} GB";
                    m.Detail = $"{used / total * 100:0}%";
                    break;
                case "DISK":
                case "NET":
                    bool disk = m.Options.Id == "DISK";
                    var a = _fast.Sum(disk ? _diskR : _netR);
                    var b = _fast.Sum(disk ? _diskW : _netW);
                    m.Series[0].Add(a);
                    m.Series[1].Add(b);
                    m.Text = Rate(a + b);
                    m.Values = disk ? [$"R {Rate(a)}", $"W {Rate(b)}"] : [$"\u2193 {Rate(a)}", $"\u2191 {Rate(b)}"];
                    m.Detail = disk ? $"R {Rate(a)}  W {Rate(b)}" : $"\u2193 {Rate(a)}  \u2191 {Rate(b)}";
                    break;
                case "GPU 3D":
                    m.Series[0].Add(_gpuValue);
                    m.Text = $"{_gpuValue:0}%";
                    m.Label = "GPU " + _busiest switch
                    {
                        "VideoEncode" => "VENC", "VideoDecode" => "VDEC", "Copy" => "COPY", "Cuda" => "CUDA",
                        "LegacyOverlay" => "OVER", var other => other.Length > 4 ? other[..4].ToUpperInvariant() : other,
                    };
                    break;
                case "GPU MEM":
                    m.Series[0].Add(_gpuMemValue);
                    m.Text = $"{_gpuMemValue:0.0} GB";
                    break;
            }
        }
    }

    /// <summary>Instances are per process; sum them per engine type and report the busiest type.</summary>
    float BusiestEngine()
    {
        var lookup = _engines.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (var key in _engines.Keys) _engines[key] = 0;
        _gpu.Read(_gpuEngine, (name, value) =>
        {
            int at = name.LastIndexOf("engtype_");
            if (at < 0 || value <= 0) return;
            var type = name[(at + 8)..];
            lookup.TryGetValue(type, out var total);
            lookup[type] = total + value;
        });
        double max = 0;
        _busiest = "3D";
        foreach (var (type, v) in _engines)
            if (v > max) (max, _busiest) = (v, type);
        return (float)Math.Min(100, max);
    }

    static string Rate(float bytes) => bytes >= 1 << 20 ? $"{bytes / (1 << 20):0.0}MB/s" : $"{bytes / 1024:0}KB/s";

    static (float used, float total) Memory()
    {
        var s = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref s);
        const float gb = 1 << 30;
        return ((s.TotalPhys - s.AvailPhys) / gb, s.TotalPhys / gb);
    }

    static float DedicatedGpuGigabytes()
    {
        long total = 0;
        using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        foreach (var sub in cls?.GetSubKeyNames() ?? [])
        {
            if (!int.TryParse(sub, out _)) continue;
            using var key = cls!.OpenSubKey(sub);
            if (key?.GetValue("HardwareInformation.qwMemorySize") is long size) total += size;
        }
        return total / (float)(1 << 30);
    }

    public void Dispose()
    {
        lock (_fast)
        {
            _disposed = true;
            _fast.Dispose();
            _gpu.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
