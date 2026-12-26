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
        Assert.Equal("It or another service in the same process is working right now", (Item(RunState.InUse) with { SharedWith = 1 }).Why);
        Assert.Equal("Used by Windows Scan", Item(RunState.InUse, new("Windows Scan", null)).Why);
        Assert.Null(Item(RunState.Idle).Why);
        Assert.Null(Item(RunState.Unknown).Why);
    }

    /// <summary>On some PCs, a dozen services of Windows share one process. Stopping one of them does not end it.</summary>
    [Fact]
    public void What_a_shared_process_takes_does_not_count_for_one_service()
    {
        var process = Sample.Process(11, 0, "svchost.exe") with { Memory = 70 << 20, Threads = 40, Handles = 900 };
        var alone = Item(RunState.Idle) with { Processes = [process] };
        Assert.Equal((70L << 20, 40, 900), (alone.Memory, alone.Threads, alone.Handles));
        var shared = alone with { SharedWith = 11 };
        Assert.Equal((0L, 0, 0), (shared.Memory, shared.Threads, shared.Handles));
    }
}
