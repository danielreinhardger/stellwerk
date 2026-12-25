using System.Globalization;
using Stellwerk.Core.Running;

namespace Stellwerk.Tests.Running;

public class IdleTimerTests
{
    static readonly DateTime Start = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);
    static DateTime At(int minute) => Start.AddMinutes(minute);
    static bool TooEarly() => throw new InvalidOperationException("the costly question was asked too early");

    [Fact]
    public void Stops_only_after_ten_quiet_minutes()
    {
        var (timer, stop) = IdleTimer.Check(null, 7, 1000, TooEarly, At(0));
        Assert.False(stop);
        (timer, stop) = IdleTimer.Check(timer, 7, 1010, TooEarly, At(5));
        Assert.False(stop);
        Assert.Equal(new(7, 1010, At(0)), timer);
        (_, stop) = IdleTimer.Check(timer, 7, 1020, isInUse: () => false, At(10));
        Assert.True(stop);
    }

    [Theory]
    [InlineData(7, 1000, true)]
    [InlineData(7, 1251, false)]
    [InlineData(8, 1000, false)]
    public void Use_work_or_a_restart_begins_the_time_again(int pid, long cpuMs, bool isInUse)
    {
        var (next, stop) = IdleTimer.Check(new(7, 1000, At(0)), pid, cpuMs, () => isInUse, At(30));
        Assert.False(stop);
        Assert.Equal(new(pid, cpuMs, At(30)), next);
    }

    [Fact]
    public void A_little_housekeeping_still_counts_as_quiet() =>
        Assert.True(IdleTimer.Check(new(7, 1000, At(0)), 7, 1250, () => false, At(30)).Stop);

    [Fact]
    public void Setting_the_clock_back_never_stops_anything() =>
        Assert.False(IdleTimer.Check(new(7, 1000, At(60)), 7, 1000, () => false, At(30)).Stop);

    [Fact]
    public void Survives_the_registry_in_any_language()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new("de-DE");
            var timer = new IdleTimer(7, 12345, Start);
            Assert.Equal("7|12345|2026-12-25T08:00:00.0000000Z", timer.Write());
            Assert.Equal(timer, IdleTimer.Parse(timer.Write()));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("x|y|z")]
    [InlineData("1|2")]
    [InlineData("1|2|yesterday")]
    public void Text_that_makes_no_sense_is_ignored(string? text) => Assert.Null(IdleTimer.Parse(text));
}
