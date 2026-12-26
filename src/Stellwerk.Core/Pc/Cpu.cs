using System.Diagnostics.Eventing.Reader;

namespace Stellwerk.Core.Pc;

/// <summary>
/// Load and GHz as Task Manager shows them. DeepSleep = share of time in a sleep state below C1, 0 to 1.
/// Watts = the whole CPU package, if the PC can tell.
/// </summary>
public sealed record CpuState(double Load, double GHz, double DeepSleep, double? Watts);

/// <summary>Reads Windows' performance counters. Every value is the average since the last reading, so keep one instance.</summary>
public sealed class CpuMeter : IDisposable
{
    const int SleepStateCount = 2;              // position in the event Windows writes about each core at the start

    /// <summary>"Processor Information", and the numbers of the counters in it. "Base" is what an average is divided by.</summary>
    static readonly Guid Processor = new("b4fc721a-0378-476f-89ba-a5a79f810b36");
    const int C2Time = 10, C3Time = 11, Utility = 26, UtilityBase = 27, Megahertz = 33, MegahertzBase = 34;

    /// <summary>"Energy Meter".</summary>
    static readonly Guid Energy = new("06ebf20d-17fb-4338-a08d-7a99f17ca678");
    const int Milliwatts = 3, MilliwattsBase = 4;

    readonly CounterSet _processor = new(Processor, "_Total"), _energy = new(Energy, "RAPL_Package0_PKG");
    CounterReading? _lastProcessor, _lastEnergy;

    public CpuMeter() => (_lastProcessor, _lastEnergy) = (_processor.Read(), _energy.Read());

    /// <summary>Null when Windows has no values yet or its counters are damaged.</summary>
    public CpuState? Read()
    {
        var (before, energyBefore) = (_lastProcessor, _lastEnergy);
        var (now, energy) = (_lastProcessor, _lastEnergy) = (_processor.Read(), _energy.Read());
        if (now is null || before is null) return null;
        if (now.AverageSince(before, Utility, UtilityBase) is not { } percent) return null;
        if (now.AverageSince(before, Megahertz, MegahertzBase) is not { } megahertz) return null;
        var deepSleep = (now.ShareSince(before, C2Time) ?? 0) + (now.ShareSince(before, C3Time) ?? 0);
        var milliwatts = energyBefore is null ? null : energy?.AverageSince(energyBefore, Milliwatts, MilliwattsBase);
        return new(
            Load: Math.Clamp(percent / 100, 0, 1),      // it goes above 100 while the CPU boosts
            GHz: megahertz / 1000,
            DeepSleep: Math.Clamp(deepSleep, 0, 1),
            Watts: milliwatts > 0 ? milliwatts / 1000 : null);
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
        _processor.Dispose();
        _energy.Dispose();
    }
}
