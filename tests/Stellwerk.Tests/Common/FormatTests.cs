using Stellwerk.Common;

namespace Stellwerk.Tests.Common;

public class FormatTests
{
    [Fact]
    public void Small_sizes_get_a_decimal_and_large_ones_change_the_unit()
    {
        const long megabyte = 1 << 20;
        Assert.Equal($"{1.5:0.0} MB", Format.Bytes(megabyte * 3 / 2));
        Assert.Equal("10 MB", Format.Bytes(10 * megabyte));
        Assert.Equal($"{2.0:0.0} GB", Format.Bytes(2048 * megabyte));
    }

    [Fact]
    public void One_thing_is_not_called_things()
    {
        Assert.Equal(["0 services", "1 service", "2 services"], new[] { 0, 1, 2 }.Select(n => Format.Count(n, "service")));
        Assert.Equal("3 parts left", Format.Count(3, "part left", "parts left"));
    }

    [Fact]
    public void Recent_times_are_named_and_durations_rounded_down()
    {
        Assert.StartsWith("today, ", Format.When(DateTime.Now));
        Assert.StartsWith("yesterday, ", Format.When(DateTime.Today.AddMinutes(-1)));
        Assert.Contains(DateTime.Today.AddDays(-9).ToString("d"), Format.When(DateTime.Today.AddDays(-9)));
        Assert.Equal("less than a minute", Format.Duration(TimeSpan.FromSeconds(59)));
        Assert.Equal("1 hour", Format.Duration(TimeSpan.FromMinutes(119)));
        Assert.Equal("2 days", Format.Duration(TimeSpan.FromHours(71)));
    }
}
