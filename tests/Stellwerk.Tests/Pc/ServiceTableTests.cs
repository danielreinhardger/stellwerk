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
}
