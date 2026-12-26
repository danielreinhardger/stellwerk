using System.Runtime.InteropServices;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class CounterSetTests
{
    /// <summary>GitHub's test machines are virtual, and those may have no counters.</summary>
    static readonly bool IsHosted = Environment.GetEnvironmentVariable("CI") == "true";
    static readonly Guid Processor = new("b4fc721a-0378-476f-89ba-a5a79f810b36");

    /// <summary>An answer as Windows gives it: one counter of 8 bytes and one of 4, which is filled up to 8.</summary>
    static byte[] Answer(int status = 0, int kind = 2) =>
    [
        .. Numbers(0, 1), .. Long(0), .. Long(7000), .. Long(0), .. Long(0), .. Long(0),
        .. Numbers(status, kind, 0, 0),
        .. Numbers(16, 2, 26, 27),
        .. Numbers(8, 16), .. Long(5_000_000_000),
        .. Numbers(4, 16, 300, 0),
    ];

    static byte[] Numbers(params int[] numbers) => MemoryMarshal.AsBytes<int>(numbers).ToArray();
    static byte[] Long(long number) => BitConverter.GetBytes(number);

    [Fact]
    public void An_answer_is_taken_apart()
    {
        var reading = CounterSet.Parse(Answer());
        Assert.NotNull(reading);
        Assert.Equal(7000, reading.Time);
        Assert.Equal(new(5_000_000_000, IsShort: false), reading.Counts[26]);
        Assert.Equal(new(300, IsShort: true), reading.Counts[27]);
        Assert.Equal(2, reading.Counts.Count);
    }

    [Fact]
    public void An_error_is_no_reading()
    {
        Assert.Null(CounterSet.Parse(Answer(status: 3, kind: 0)));
        Assert.Null(CounterSet.Parse([]));
    }

    [Fact]
    public void An_answer_that_ends_too_early_is_no_reading()
    {
        var whole = Answer();
        for (var length = 0; length < whole.Length - 8; length++) Assert.Null(CounterSet.Parse(whole.AsSpan(0, length)));
    }

    static CounterReading At(long time, params (int Counter, Count Count)[] counts) =>
        new(time, counts.ToDictionary(c => c.Counter, c => c.Count));

    [Fact]
    public void Averages_and_shares_come_from_the_difference()
    {
        var before = At(1000, (1, new(500, IsShort: false)), (2, new(10, IsShort: true)));
        var now = At(3000, (1, new(900, IsShort: false)), (2, new(18, IsShort: true)));
        Assert.Equal(50, now.AverageSince(before, 1, 2));
        Assert.Equal(0.2, now.ShareSince(before, 1));
        Assert.Null(now.AverageSince(before, 1, 3));
        Assert.Null(now.ShareSince(now, 1));
    }

    /// <summary>Some start again after a few minutes, and Home would then have no CPU for a moment.</summary>
    [Fact]
    public void Short_counters_may_start_again_and_long_ones_are_then_unknown()
    {
        Assert.Equal(15, new Count(5, IsShort: true).Since(new(uint.MaxValue - 9, IsShort: true)));
        Assert.Null(new Count(5, IsShort: false).Since(new(500, IsShort: false)));
    }

    [Fact]
    public void What_does_not_exist_has_no_reading()
    {
        using var set = new CounterSet(Guid.NewGuid(), "_Total");
        using var instance = new CounterSet(Processor, "nothing of that name");
        Assert.Null(set.Read());
        Assert.Null(instance.Read());
    }

    /// <summary>The counters have no names here, so this compares them with what the performance monitor finds by name.</summary>
    [Fact]
    public void The_cpu_reads_the_same_as_by_name()
    {
        using var theirs = new CountersByName(
            @"\Processor Information(_Total)\% Processor Utility", @"\Processor Information(_Total)\Actual Frequency",
            @"\Processor Information(_Total)\% C2 Time", @"\Energy Meter(RAPL_Package0_PKG)\Power");
        using var ours = new CpuMeter();
        theirs.Read();      // so that both begin at the same moment, because the load changes all the time
        Thread.Sleep(1500);
        var (cpu, named) = (ours.Read(), theirs.Read());
        if (cpu is null && IsHosted) return;
        Assert.NotNull(cpu);
        Assert.Equal(Math.Clamp(named[0]!.Value / 100, 0, 1), cpu.Load, tolerance: 0.05);
        Assert.Equal(named[1]!.Value / 1000, cpu.GHz, tolerance: 0.3);
        Assert.True(cpu.DeepSleep >= named[2]!.Value / 100 - 0.05);
        Assert.Equal(named[3] is > 0, cpu.Watts is not null);
        if (cpu.Watts is { } watts) Assert.InRange(watts, named[3]!.Value / 1000 * 0.7, named[3]!.Value / 1000 * 1.3);
    }

    /// <summary>PDH, which is how others read these counters.</summary>
    sealed class CountersByName : IDisposable
    {
        const uint AsUncappedDouble = 0x8200;
        readonly nint _query;
        readonly nint[] _counters;

        public CountersByName(params string[] paths)
        {
            Assert.Equal(0u, PdhOpenQueryW(null, 0, out _query));
            _counters = [.. paths.Select(path => PdhAddEnglishCounterW(_query, path, 0, out var counter) == 0 ? counter : 0)];
            _ = PdhCollectQueryData(_query);
        }

        public double?[] Read()
        {
            _ = PdhCollectQueryData(_query);
            return [.. _counters.Select(c =>
                c != 0 && PdhGetFormattedCounterValue(c, AsUncappedDouble, 0, out var value) == 0 ? value.Number : (double?)null)];
        }

        public void Dispose() => _ = PdhCloseQuery(_query);

        [StructLayout(LayoutKind.Explicit)]
        struct CounterValue
        {
            [FieldOffset(8)] public double Number;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, nint user, out nint query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
        [DllImport("pdh.dll")]
        static extern uint PdhGetFormattedCounterValue(nint counter, uint format, nint type, out CounterValue value);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    }
}
