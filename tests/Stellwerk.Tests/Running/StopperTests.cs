using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class StopperTests : TemporaryFolder
{
    static RunningItem Item(ProcessEntry process) =>
        new() { Id = "app:x", Name = "x", State = RunState.Unknown, Processes = [process] };

    [Fact]
    public async Task Hits_the_same_process_and_never_one_that_reuses_its_id()
    {
        using var ping = StartedProgram.Ping();
        var real = ping.Entry;
        Stopper.StopProgram(Item(real with { Created = real.Created.AddMinutes(-5) }));
        Assert.False(ping.Process.HasExited);

        var item = Item(real);
        var stopper = new Stopper();
        List<StopResult> heard = [];
        Assert.Equal([new StopResult(item, Problem: null)], await stopper.StopAsync([item], heard.Add));
        Assert.Equal([new StopResult(item, Problem: null)], heard);
        Assert.True(ping.Process.WaitForExit(2000));
        Assert.Equal(real.Memory, item.Memory);     // still known, to tell what is free again
    }

    [Fact]
    public void Services_are_left_to_windows() =>
        Assert.Throws<ArgumentException>(() => Stopper.StopProgram(Item(Sample.Process(11, 0, "x.exe")) with { Service = "x" }));
}
