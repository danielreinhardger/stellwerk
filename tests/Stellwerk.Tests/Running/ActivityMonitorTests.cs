using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class ActivityMonitorTests
{
    static readonly DateTime Start = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);
    static readonly ProcessEntry Quiet = Sample.Process(11, 0, "a.exe") with { CpuMs = 5000, IoBytes = 9_000_000, Switches = 700 };
    static readonly ProcessEntry Working = Quiet with { CpuMs = Quiet.CpuMs + 60_000 };

    readonly ActivityMonitor _monitor = new();

    void Look(double second, params ProcessEntry[] processes) => _monitor.Look(new(processes), Start.AddSeconds(second));

    [Fact]
    public void The_first_look_cannot_tell_anything()
    {
        Look(0, Working);
        Assert.False(_monitor.IsBusy(Working));
        Assert.Equal(0, _monitor.WakesOf(Working.Pid));
    }

    [Theory]
    [InlineData(1, 20, 0, false)]           // 2% of one core
    [InlineData(1, 21, 0, true)]
    [InlineData(10, 200, 0, false)]         // the same per second, however long ago the last look was
    [InlineData(10, 201, 0, true)]
    [InlineData(1, 0, 100_000, false)]
    [InlineData(1, 0, 100_001, true)]
    [InlineData(10, 0, 1_000_000, false)]
    [InlineData(1, 20, 100_000, false)]     // both are looked at on their own
    public void Busy_begins_above_a_threshold(double seconds, long cpuMs, long bytes, bool isBusy)
    {
        var later = Quiet with { CpuMs = Quiet.CpuMs + cpuMs, IoBytes = Quiet.IoBytes + bytes };
        Look(0, Quiet);
        Look(seconds, later);
        Assert.Equal(isBusy, _monitor.IsBusy(later));
    }

    [Fact]
    public void Busy_lasts_for_eight_seconds_after_the_last_work()
    {
        Look(0, Quiet);
        Look(1, Working);
        Look(4, Working);
        Assert.True(_monitor.IsBusy(Working));
        Look(8.9, Working);
        Assert.True(_monitor.IsBusy(Working));
        Look(9, Working);
        Assert.False(_monitor.IsBusy(Working));
    }

    [Fact]
    public void Work_in_between_begins_the_time_again()
    {
        var workingAgain = Working with { CpuMs = Working.CpuMs + 60_000 };
        Look(0, Quiet);
        Look(1, Working);
        Look(6, workingAgain);
        Look(12, workingAgain);
        Assert.True(_monitor.IsBusy(workingAgain));
    }

    [Fact]
    public void A_process_that_got_the_id_of_another_starts_afresh()
    {
        var other = Working with { Created = Working.Created.AddMinutes(1), Switches = 90_000 };
        Look(0, Quiet);
        Look(1, other);
        Assert.False(_monitor.IsBusy(other));
        Assert.Equal(0, _monitor.WakesOf(other.Pid));

        Look(2, Working);       // and what was known about a busy one does not pass on either
        Look(3, Working with { CpuMs = Working.CpuMs + 60_000 });
        Look(4, other);
        Assert.False(_monitor.IsBusy(other));
    }

    [Fact]
    public void Wake_ups_are_counted_per_second()
    {
        Look(0, Quiet);
        Look(3, Quiet with { Switches = Quiet.Switches + 30 });
        Assert.Equal(10, _monitor.WakesOf(Quiet.Pid));
        Look(4, Quiet);         // a thread ended and took its count with it
        Assert.Equal(0, _monitor.WakesOf(Quiet.Pid));
        Assert.Equal(0, _monitor.WakesOf(13));
    }

    [Fact]
    public void A_process_that_ended_is_forgotten()
    {
        Look(0, Quiet);
        Look(1, Working with { Switches = 90_000 });
        Look(2);
        Assert.False(_monitor.IsBusy(Working));
        Assert.Equal(0, _monitor.WakesOf(Working.Pid));
    }
}
