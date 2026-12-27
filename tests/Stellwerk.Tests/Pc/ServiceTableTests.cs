using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class ServiceTableTests
{
    [Fact]
    public void Lists_running_services_without_administrator_rights()
    {
        var running = ServiceTable.Read();
        Assert.Contains(running, s => s.Is("RpcSs") && s.Pid > 0 && !s.CanStop);
        Assert.InRange(running.Count, 31, 500);
    }

    [Theory]
    [InlineData("CDPUserSvc", true)]
    [InlineData("cdpusersvc_1a2b", true)]       // the copy of one user
    [InlineData("CDPUserSvc2", false)]
    [InlineData("CDPUser", false)]
    public void Knows_the_copies_of_a_service_per_user(string running, bool isSame) =>
        Assert.Equal(isSame, new RunningService(running, "", 0, true).Is("CDPUserSvc"));

    [Fact]
    public void Knows_the_start_type() => Assert.Equal(
        (StartType.Automatic, null),
        (WindowsServices.StartTypeOf("RpcSs"), WindowsServices.StartTypeOf("no-such-service")));

    static RunningService Service(string name, int pid) => new(name, name, pid, CanStop: true);

    [Fact]
    public void Knows_whether_a_service_has_a_process_of_its_own()
    {
        RunningService[] running = [Service("Alone", 1), Service("One", 2), Service("Two", 2), Service("PerUser_1a2b", 3)];
        Assert.False(ServiceTable.SharesProcess(running, "Alone"));
        Assert.False(ServiceTable.SharesProcess(running, "peruser"));
        Assert.True(ServiceTable.SharesProcess(running, "one"));
        Assert.False(ServiceTable.SharesProcess(running, "NotRunning"));
    }

    /// <summary>Windows stops those that need it along with it, so they count as one.</summary>
    [Fact]
    public void Services_that_stop_together_may_share_a_process()
    {
        RunningService[] running = [Service("One", 2), Service("NeedsOne", 2), Service("AlsoNeedsOne", 4), Service("Stranger", 4)];
        Assert.False(ServiceTable.SharesProcess(running, "One", "NeedsOne"));
        Assert.True(ServiceTable.SharesProcess(running, "One", "NeedsOne", "AlsoNeedsOne"));
    }
}
