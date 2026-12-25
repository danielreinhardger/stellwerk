using System.IO;
using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Details;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Lists;

/// <summary>The services here do not exist, so nothing depends on this PC.</summary>
public class ServiceListTests
{
    static readonly string Nowhere = Path.Combine(Path.GetTempPath(), "StellwerkTest-none");
    static readonly Journal NoHistory = new(Nowhere);
    static readonly ServiceDetails Details = new(NoHistory, new UsageLog(Path.Combine(Nowhere, "usage.json")));
    static readonly ServiceList List = new(NoHistory, Details);
    static readonly ServiceRule Rule = new("NoSuchService", "Manual", Lose: "Faxes.", Recommended: true);

    static ServiceInfo Service(string start, bool running = false, string? company = null) =>
        new("NoSuchService", "Fax (NoSuchService)", start, running, company);

    [Fact]
    public void A_service_that_can_be_trimmed_offers_the_change()
    {
        var row = List.RowOf(Rule, Service("Automatic", running: true), wasChangedBack: false);
        Assert.Equal(("Can be trimmed", "Automatic → Manual", Tone.None, ""), (row.Group.Name, row.State, row.Tone, row.Meta));
        Assert.Equal("You lose: Faxes.", row.Detail);
        Assert.Equal((true, true, Glyphs.Services), (row.CanSelect, row.IsRecommended, row.Glyph));
    }

    [Fact]
    public void Nothing_is_recommended_on_a_pc_of_a_company()
    {
        var list = new ServiceList(NoHistory, Details, isManaged: true);
        Assert.False(list.RowOf(Rule, Service("Automatic"), wasChangedBack: false).IsRecommended);
    }

    [Fact]
    public void A_service_that_was_changed_back_stands_out()
    {
        var row = List.RowOf(Rule with { Recommended = false }, Service("Automatic"), wasChangedBack: true);
        Assert.Equal(("Changed back", Tone.Warn, false), (row.Group.Name, row.Tone, row.IsRecommended));
    }

    [Fact]
    public void A_service_that_is_set_only_tells_its_state()
    {
        var row = List.RowOf(Rule with { For = "Sends faxes.", Back = "Starts again with a fax.", Glyph = "E749" },
            Service("Manual", running: true), wasChangedBack: false);
        Assert.Equal(("Already set", "Manual", Tone.Good, "Running"), (row.Group.Name, row.State, row.Tone, row.Meta));
        Assert.Equal(("Sends faxes. Starts again with a fax.", "\uE749"), (row.Detail, row.Glyph));
        Assert.Equal((false, false), (row.CanSelect, row.IsRecommended));
    }

    [Theory]
    [InlineData("Contoso", "Contoso")]
    [InlineData(null, "an unknown vendor")]
    public void A_service_of_another_vendor_is_offered_but_not_recommended(string? company, string vendor)
    {
        var detail = $"From {vendor}. As Manual it only starts when a program asks for it. "
            + "Leave it if it protects, backs up, encrypts or cools this PC.";
        var row = List.RowOf(Service("Automatic (delayed)", company: company));
        Assert.Equal(("Fax", detail), (row.Title, row.Detail));
        Assert.Equal(("Other vendors, starting with Windows", "Automatic (delayed) → Manual"), (row.Group.Name, row.State));
        Assert.Equal((true, false), (row.CanSelect, row.IsRecommended));
    }

    [Fact]
    public void A_service_left_alone_says_why_and_cannot_be_selected()
    {
        var row = List.RowOf(new KeepRule("NoSuchService", "Something needs it."), Service("Automatic"));
        Assert.Equal(("Left alone on purpose", "Something needs it.", "Automatic"), (row.Group.Name, row.Detail, row.State));
        Assert.False(row.CanSelect);
    }

    [Fact]
    public void The_change_set_has_one_step_per_row()
    {
        var row = List.RowOf(Rule, Service("Automatic"), wasChangedBack: false);
        var one = List.Plan([row]);
        Assert.Equal(("Services", "Change 1 service"), (one.Area, one.Title));
        var item = Assert.Single(one.Items);
        Assert.Equal((ServiceOperation.Id, "NoSuchService", "Manual"), (item.Op, item.Target, item.After));
        Assert.Equal("Change 2 services", List.Plan([row, row]).Title);
    }

    [Fact]
    public async Task Every_row_belongs_to_a_group_of_the_page()
    {
        var found = new Collector();
        await List.LoadAsync(found);        // only reads
        Assert.NotEmpty(found.Rows);
        Assert.All(found.Rows, row => Assert.Contains(row.Group, List.Groups));
    }
}
