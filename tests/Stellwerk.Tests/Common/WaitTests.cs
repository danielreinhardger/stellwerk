using System.Diagnostics;
using Stellwerk.Core.Common;

namespace Stellwerk.Tests.Common;

public class WaitTests
{
    [Fact]
    public void Ends_as_soon_as_it_has_happened()
    {
        var looks = 0;
        var time = Stopwatch.StartNew();
        Assert.True(Wait.Until(() => ++looks == 2, TimeSpan.FromMinutes(1)));
        Assert.Equal(2, looks);
        Assert.InRange(time.Elapsed.TotalSeconds, 0, 20);
    }

    [Fact]
    public void Gives_up_in_the_end() => Assert.False(Wait.Until(() => false, TimeSpan.FromMilliseconds(50)));
}
