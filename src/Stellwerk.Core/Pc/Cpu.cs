using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>
/// Load and GHz as Task Manager shows them. DeepSleep = share of time in a sleep state below C1, 0 to 1.
/// Watts = the whole CPU package, if the PC can tell.
/// </summary>
public sealed record CpuState(double Load, double GHz, double DeepSleep, double? Watts);

/// <summary>Reads Windows' performance counters. Every value is the average since the last reading, so keep one instance.</summary>
public sealed class CpuMeter : IDisposable
{
    const uint AsUncappedDouble = 0x8200;       // "% Processor Utility" goes above 100 while the CPU boosts
    const uint LastValidStatus = 1;
    const int SleepStateCount = 2;              // position in the event Windows writes about each core at the start

    readonly nint _query, _load, _megahertz, _c2, _c3, _milliwatts;

    public CpuMeter()
    {
        if (PdhOpenQueryW(null, 0, out _query) != 0) return;
        const string cpu = @"\Processor Information(_Total)\";
        _load = Add(cpu + "% Processor Utility");
        _megahertz = Add(cpu + "Actual Frequency");
        _c2 = Add(cpu + "% C2 Time");
        _c3 = Add(cpu + "% C3 Time");
        _milliwatts = Add(@"\Energy Meter(RAPL_Package0_PKG)\Power");
        _ = PdhCollectQueryData(_query);
    }

    /// <summary>Null when Windows has no values yet or its counters are damaged.</summary>
    public CpuState? Read()
    {
        if (_query == 0 || PdhCollectQueryData(_query) != 0) return null;
        if (Value(_load) is not { } load || Value(_megahertz) is not { } megahertz) return null;
        var deepSleep = (Value(_c2) ?? 0) + (Value(_c3) ?? 0);
        return new(
            Load: Math.Clamp(load / 100, 0, 1),
            GHz: megahertz / 1000,
            DeepSleep: Math.Clamp(deepSleep / 100, 0, 1),
            Watts: Value(_milliwatts) is > 0 and var milliwatts ? milliwatts / 1000 : null);
    }

    /// <summary>How many sleep states the BIOS offered at the last start, as Windows wrote it down. Null when that is unknown.</summary>
    public static int? SleepStates()
    {
        const string query = "*[System[Provider[@Name='Microsoft-Windows-Kernel-Processor-Power'] and EventID=55]]";
        try
        {
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true });
            using var newest = reader.ReadEvent();
            return newest?.Properties is { Count: > SleepStateCount } values ? Convert.ToInt32(values[SleepStateCount].Value) : null;
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException or FormatException or InvalidCastException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_query != 0) _ = PdhCloseQuery(_query);
    }

    nint Add(string path) => PdhAddEnglishCounterW(_query, path, 0, out var counter) == 0 ? counter : 0;

    static double? Value(nint counter) =>
        counter != 0 && PdhGetFormattedCounterValue(counter, AsUncappedDouble, 0, out var value) == 0 && value.Status <= LastValidStatus
            ? value.Number
            : null;

    [StructLayout(LayoutKind.Explicit)]
    struct CounterValue
    {
        [FieldOffset(0)] public uint Status;
        [FieldOffset(8)] public double Number;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(nint counter, uint format, nint type, out CounterValue value);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
}
