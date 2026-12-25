using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class RunningItemTests
{
    static RunningItem Item(RunState state, User? by = null) =>
        new() { Id = "app:x", Name = "x", State = state, Processes = [Sample.Process(11, 0, "x.exe")], By = by };

    [Fact]
    public void Says_why_it_cannot_be_stopped()
    {
        Assert.Equal("Refuses to stop. It ends at the next restart.", Item(RunState.Fixed).Why);
        Assert.Equal("Working right now", Item(RunState.InUse).Why);
        Assert.Equal("Used by Windows Scan", Item(RunState.InUse, new("Windows Scan", null)).Why);
        Assert.Null(Item(RunState.Idle).Why);
        Assert.Null(Item(RunState.Unknown).Why);
    }
}
