using Stellwerk.Core.Running;

namespace Stellwerk.Tests.Running;

public class OnDemandServicesTests
{
    [Theory]
    [InlineData("RpcSs")]
    [InlineData("GamingServices")]      // on the list, but it refuses to stop
    [InlineData("LanmanServer")]
    public void Only_services_from_the_list_are_stopped(string service)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => OnDemandServices.Stop(service));
        Assert.Equal($"{service} is not on the list of services that can be stopped.", refused.Message);
    }

    [Theory]
    [InlineData("stopped", null)]
    [InlineData("used:Windows Scan", "In use by Windows Scan.")]
    [InlineData("failed:It did not stop within 20 seconds.", "It did not stop within 20 seconds.")]
    [InlineData("something else", "something else")]
    public void Answers_of_the_task_are_explained(string outcome, string? shown) => Assert.Equal(shown, StopRequest.Explain(outcome));
}
