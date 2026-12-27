using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;

namespace Stellwerk.Tests.Running;

public class OnDemandServicesTests
{
    [Theory]
    [InlineData("RpcSs")]
    [InlineData("GamingServices")]      // on the list, but it refuses to stop
    [InlineData("InstallService")]      // on the list, but it crashes when it is stopped
    [InlineData("LanmanServer")]
    public void Only_services_from_the_list_are_stopped(string service)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => OnDemandServices.RuleFor(service));
        Assert.Equal($"{service} is not on the list of services that can be stopped.", refused.Message);
    }

    /// <summary>Asks about what runs on this PC. It is refused before anything is tried, and the tests have no rights to stop it.</summary>
    [Fact]
    public void A_service_that_shares_its_process_is_left_alone()
    {
        var running = ServiceTable.Read();
        foreach (var rule in ServiceCatalog.Default.OnDemand.Where(r => ServiceTable.SharesProcess(running, r.Name)))
        {
            var refused = Assert.Throws<InvalidOperationException>(() => new OnDemandServices().Stop(rule.Name));
            Assert.Equal(OnDemandServices.Shared, refused.Message);
        }
    }

    [Theory]
    [InlineData("stopped", null)]
    [InlineData("used", "Something uses it right now.")]
    [InlineData("failed:It did not stop within 20 seconds.", "It did not stop within 20 seconds.")]
    [InlineData("something else", "something else")]
    public void Answers_of_the_task_are_explained(string outcome, string? shown) => Assert.Equal(shown, StopRequest.Explain(outcome));
}
