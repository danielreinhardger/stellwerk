using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class CpuMeterTests
{
    /// <summary>GitHub's test machines are virtual, and those may have no counters.</summary>
    static readonly bool IsHosted = Environment.GetEnvironmentVariable("CI") == "true";

    [Fact]
    public void Values_are_plausible()
    {
        using var meter = new CpuMeter();
        Thread.Sleep(1000);     // each value is an average since the last reading
        var cpu = meter.Read();
        if (cpu is null && IsHosted) return;
        Assert.NotNull(cpu);
        Assert.InRange(cpu.Load, 0.0001, 1);
        Assert.InRange(cpu.GHz, 0.2, 7);
        Assert.InRange(cpu.DeepSleep, 0, 1);
        if (cpu.Watts is { } watts) Assert.InRange(watts, 0.5, 500);
        Assert.InRange(CpuMeter.SleepStates() ?? 0, 0, 12);
    }
}
