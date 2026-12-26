using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Services;

public class ServiceOperationTests
{
    /// <summary>Windows needs it and never lets anyone change it, so nothing here can do harm.</summary>
    const string Critical = "RpcSs";

    readonly ServiceOperation _operation = new();

    [Fact]
    public void Never_disables_a_service_windows_needs()
    {
        var item = ServiceOperation.Plan(Critical, StartType.Disabled);
        new StepRunner([_operation]).Run(item, Direction.Apply, NoObserver.Instance);
        Assert.Equal(ItemStatus.Failed, item.Status);
        Assert.Contains("Windows needs this service", item.Message);
    }

    [Fact]
    public void Refuses_a_forged_undo_record_for_a_service_windows_needs()
    {
        var forged = new ChangeItem { Op = ServiceOperation.Id, Target = Critical, Label = "Harmless", Before = StartType.Disabled };
        new StepRunner([_operation]).Run(forged, Direction.Undo, NoObserver.Instance);
        Assert.NotEqual(ItemStatus.Undone, forged.Status);
        Assert.Contains("Windows needs this service", forged.Message);
    }

    /// <summary>None of the names exist or can be changed without administrator rights, so nothing happens on this PC.</summary>
    [Theory]
    [InlineData("disk", "This is a driver.")]
    [InlineData("Spooler", "only disables services that are on its list")]
    [InlineData("WlanSvc", "Windows needs this service")]
    public void Refuses_to_disable_what_nobody_was_offered(string service, string reason) =>
        AssertRefused(service, StartType.Disabled, reason);

    /// <summary>One approval that looks harmless could turn on services such as remote access to the registry.</summary>
    [Theory]
    [InlineData("Spooler", StartType.Manual, "not on Stellwerk's list")]
    [InlineData("Spooler", StartType.Automatic, "not on Stellwerk's list")]
    [InlineData("seclogon", StartType.Automatic, "not on Stellwerk's list")]
    [InlineData("nsi", StartType.Manual, "Windows needs")]                      // Windows would stop Dhcp and others with it
    [InlineData("webthreatdefusersvc\\", StartType.Manual, "does not exist")]    // the registry would ignore the backslash
    [InlineData("webthreatdefusersvc\0", StartType.Manual, "does not exist")]     // and Windows everything after this character
    [InlineData("WpnUserService_1a2b3c", StartType.Manual, "Windows needs this service")]
    [InlineData("no/such", StartType.Manual, "does not exist")]
    public void Refuses_to_change_what_nobody_was_offered(string service, string startType, string reason) =>
        AssertRefused(service, startType, reason);

    void AssertRefused(string service, string startType, string reason)
    {
        var forged = new ChangeItem { Op = ServiceOperation.Id, Target = service, Before = startType, After = startType };
        foreach (var way in new Action<ChangeItem, StepProgress>[] { _operation.Apply, _operation.Undo })
            Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => way(forged, NoObserver.Progress(forged))).Message);
    }

    /// <summary>What the page offers must not be refused after the approval.</summary>
    [Fact]
    public void No_service_from_the_list_is_needed_by_Windows() => Assert.All(ServiceCatalog.Default.Trim, rule =>
    {
        Assert.False(ServiceCatalog.IsCritical(rule.Name));
        Assert.DoesNotContain(WindowsServices.Dependents(rule.Name), ServiceCatalog.IsCritical);
    });

    [Fact]
    public void The_history_tells_what_undo_would_really_change()
    {
        var forged = new ChangeItem
        {
            Op = ServiceOperation.Id,
            Target = "RemoteRegistry",
            Before = StartType.Automatic,
            After = StartType.Disabled,
            Label = "Harmless",
        };
        Assert.Equal("RemoteRegistry: Automatic → Disabled", Stellwerk.Core.Operations.LabelOf(forged));
    }

    [Fact]
    public void Prepare_notes_what_windows_stops_along_with_it()
    {
        const string network = "nsi";       // runs on every PC, and so does what needs it
        var item = ServiceOperation.Plan(network, StartType.Manual);
        _operation.Prepare([item]);
        Assert.Contains("Dhcp", item.Data["dependents"].Split(','));

        var stays = ServiceOperation.Plan(network, StartType.Automatic);       // nothing is stopped then
        _operation.Prepare([stays]);
        Assert.False(stays.Data.ContainsKey("dependents"));
    }

    [Fact]
    public void Plan_says_what_changes()
    {
        var item = ServiceOperation.Plan(Critical, StartType.Disabled);
        Assert.Equal("RpcSs: Automatic → Disabled", item.Label);
        Assert.True(_operation.NeedsAdmin(item));
    }

    [Fact]
    public void Prepare_notes_the_start_type_and_whether_it_runs()
    {
        var item = ServiceOperation.Plan(Critical, StartType.Disabled);
        _operation.Prepare([item]);
        Assert.Equal(StartType.Automatic, item.Before);
        Assert.Equal("True", item.Data["running"]);
    }

    [Fact]
    public void Prepare_refuses_a_service_that_does_not_exist()
    {
        var item = ServiceOperation.Plan("no-such-service", StartType.Disabled);
        var refused = Assert.Throws<InvalidOperationException>(() => _operation.Prepare([item]));
        Assert.Equal("Service no-such-service does not exist.", refused.Message);
    }
}
