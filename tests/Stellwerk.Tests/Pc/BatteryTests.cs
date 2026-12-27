using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class BatteryTests
{
    /// <summary>When Windows does not know, there may be one.</summary>
    [Theory]
    [InlineData(128, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(9, true)]
    [InlineData(255, true)]
    public void Only_a_clear_no_means_that_there_is_none(byte flags, bool isThere) => Assert.Equal(isThere, Battery.IsThereBy(flags));
}
