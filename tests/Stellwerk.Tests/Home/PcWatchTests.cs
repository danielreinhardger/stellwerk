using Stellwerk.Core.Running;
using Stellwerk.Home;

namespace Stellwerk.Tests.Home;

public class PcWatchTests
{
    /// <summary>Only reads from this PC.</summary>
    [Fact]
    public async Task One_call_tells_everything_home_shows()
    {
        var folder = Directory.CreateTempSubdirectory("stellwerk-").FullName;
        var look = await new PcWatch(new UsageLog(Path.Combine(folder, "usage.json"))).LookAsync();
        Assert.True(look.Scan.Load.Processes > 0);
        Assert.True(look.Scan.Load.Services > 0);
        Assert.InRange(look.Scan.Load.Memory.Used, 1, look.Scan.Load.Memory.Total);
        Directory.Delete(folder, recursive: true);
    }
}
