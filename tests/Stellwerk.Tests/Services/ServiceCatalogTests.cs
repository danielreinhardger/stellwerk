using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Tests.Services;

public class ServiceCatalogTests
{
    static readonly ServiceCatalog Catalog = ServiceCatalog.Default;

    /// <summary>May be stopped although nothing shows who uses it: all that anyone can miss is a window of AutoPlay.</summary>
    const string WithoutSigns = "ShellHWDetection";

    [Fact]
    public void Never_touches_critical_services()
    {
        Assert.NotEmpty(Catalog.Trim);
        Assert.All(Catalog.Trim, rule =>
        {
            Assert.False(ServiceCatalog.IsCritical(rule.Name));
            Assert.Contains(rule.Target, new[] { StartType.Manual, StartType.Disabled });
        });
        Assert.DoesNotContain(Catalog.OnDemand, rule => ServiceCatalog.IsCritical(rule.Name));
        Assert.True(ServiceCatalog.IsCritical("rpcss"));
    }

    [Fact]
    public void No_service_is_both_changed_and_kept() =>
        Assert.Empty(Catalog.Trim.Select(t => t.Name).Intersect(Catalog.Keep.Select(k => k.Name), StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Only_manual_services_that_can_be_judged_are_stopped_on_demand()
    {
        var names = Catalog.OnDemand.Select(r => r.Name).ToList();
        Assert.Contains("StiSvc", names);
        Assert.DoesNotContain("GamingServices", names);
        Assert.All(Catalog.OnDemand, rule =>
        {
            Assert.Equal(StartType.Manual, rule.Target);
            Assert.True(rule.Idle!.Vpn || rule.Idle.VirtualMachine || rule.Idle.Processes?.Length > 0 || rule.Idle.Modules?.Length > 0
                || rule.Name == WithoutSigns);
        });
    }

    /// <summary>One that is never stopped has to say why, and one that says so must not be stopped.</summary>
    [Fact]
    public void A_service_that_stays_says_why()
    {
        Assert.EndsWith("so Stellwerk leaves it alone.", Catalog.RuleFor("InstallService")!.Stays);
        Assert.DoesNotContain(Catalog.OnDemand, rule => rule.Stays is not null);
    }

    /// <summary>Any user may have these stopped without an approval, and must not cut others off from the network with that.</summary>
    [Theory]
    [InlineData("hns")]
    [InlineData("nvagent")]
    [InlineData("SharedAccess")]
    public void Network_services_count_as_used_while_others_go_online_through_them(string service)
    {
        var idle = Catalog.RuleFor(service)!.Idle!;
        Assert.True(idle.Sharing && idle.VirtualMachine);
        Assert.Contains("wsl", idle.Processes!);
    }

    [Fact]
    public void Explains_every_service_that_can_be_stopped() => Assert.All(Catalog.OnDemand, rule =>
    {
        Assert.False(string.IsNullOrEmpty(rule.For));
        Assert.False(string.IsNullOrEmpty(rule.Back));
    });

    /// <summary>Whoever clicks "Select recommended" does not read each line.</summary>
    [Fact]
    public void Recommends_only_what_starts_again_by_itself() => Assert.All(Catalog.Trim.Where(r => r.Recommended && r.Name != "DiagTrack"),
        rule => Assert.Equal((StartType.Manual, "Nothing."), (rule.Target, rule.Lose.Split(' ')[0])));

    [Theory]
    [InlineData(StartType.Manual, StartType.Manual, true)]
    [InlineData(StartType.Manual, StartType.Disabled, true)]
    [InlineData(StartType.Manual, StartType.AutomaticDelayed, false)]
    [InlineData(StartType.Disabled, StartType.Disabled, true)]
    [InlineData(StartType.Disabled, StartType.Manual, false)]
    public void Disabled_is_as_good_as_manual_but_not_the_other_way_round(string target, string now, bool isMet) =>
        Assert.Equal(isMet, new ServiceRule("a", target, "").IsMetBy(now));

    [Fact]
    public void Finds_services_in_any_spelling()
    {
        Assert.Equal("StiSvc", Catalog.RuleFor("stisvc")?.Name);
        Assert.Null(Catalog.RuleFor("LanmanServer"));       // on the list, but only to be left alone
        Assert.True(Catalog.Knows("lanmanserver"));
        Assert.False(Catalog.Knows("no-such-service"));
    }
}
