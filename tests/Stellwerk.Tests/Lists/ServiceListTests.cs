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

    /// <summary>Whoever disables a service wants more than the list asks for. To offer Manual would turn it on again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_disabled_service_is_never_offered_as_Manual(bool wasChangedBack)
    {
        var row = List.RowOf(Rule, Service("Disabled"), wasChangedBack);
        Assert.Equal(("Already set", "Disabled", Tone.Good), (row.Group.Name, row.State, row.Tone));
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
    public void Wifi_is_offered_on_a_PC_with_a_cable_but_never_recommended()
    {
        var row = List.RowOf(new WifiState("Automatic", Syncs: true), hasCable: true, wasChangedBack: false);
        Assert.Equal(("Can be trimmed", "Wi-Fi", "Automatic → Disabled"), (row.Group.Name, row.Title, row.State));
        Assert.Equal("For a PC that always uses a cable. You lose: Wi-Fi, wireless displays and the mobile hotspot.", row.Detail);
        Assert.Equal((true, false), (row.CanSelect, row.IsRecommended));
        Assert.Equal((WifiOperation.Id, "Disabled"), (row.Change!().Op, row.Change!().After));
    }

    [Fact]
    public void Wifi_is_left_alone_without_a_cable()
    {
        var row = List.RowOf(new WifiState("Automatic", Syncs: true), hasCable: false, wasChangedBack: true);
        Assert.Equal(("Left alone on purpose", "Automatic", false), (row.Group.Name, row.State, row.CanSelect));
        Assert.Equal("This PC is not connected by cable, so it needs Wi-Fi.", row.Detail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wifi_that_is_off_only_tells_its_state(bool hasCable)
    {
        var row = List.RowOf(WifiState.Off, hasCable, wasChangedBack: false);
        Assert.Equal(("Already set", "Disabled", Tone.Good, false), (row.Group.Name, row.State, row.Tone, row.CanSelect));
    }

    [Fact]
    public void What_is_left_of_Wifi_can_be_turned_off_too()
    {
        var row = List.RowOf(new WifiState("Disabled", Syncs: true), hasCable: true, wasChangedBack: false);
        Assert.Equal(("Can be trimmed", "Sync task → off", true), (row.Group.Name, row.State, row.CanSelect));
        var back = List.RowOf(new WifiState("Automatic", Syncs: false), hasCable: true, wasChangedBack: true);
        Assert.Equal(("Changed back", Tone.Warn), (back.Group.Name, back.Tone));
    }

    [Fact]
    public void Intel_tuning_can_be_turned_off_on_a_desktop_PC_but_is_never_recommended()
    {
        var row = List.RowOfTuning(isOn: true, hasBattery: false, turnedOffHere: false);
        Assert.Equal(("Can be trimmed", "Intel Dynamic Tuning", "On → Off"), (row.Group.Name, row.Title, row.State));
        Assert.StartsWith("For desktop PCs. You lose: ", row.Detail);
        Assert.Equal((true, false, Tone.None), (row.CanSelect, row.IsRecommended, row.Tone));
        Assert.Equal((IntelTuningOperation.Id, "off"), (row.Change!().Op, row.Change!().After));
    }

    [Fact]
    public void Intel_tuning_that_an_update_turned_on_again_stands_out()
    {
        var row = List.RowOfTuning(isOn: true, hasBattery: false, turnedOffHere: true);
        Assert.Equal(("Changed back", "On → Off", Tone.Warn, true), (row.Group.Name, row.State, row.Tone, row.CanSelect));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Intel_tuning_is_left_alone_on_a_PC_with_a_battery(bool turnedOffHere)
    {
        var row = List.RowOfTuning(isOn: true, hasBattery: true, turnedOffHere);
        Assert.Equal(("Left alone on purpose", "On", Tone.None, false), (row.Group.Name, row.State, row.Tone, row.CanSelect));
        Assert.Equal("This PC has a battery, so it may need this for cooling and for saving power.", row.Detail);
    }

    /// <summary>What Stellwerk turned off is undone under History. Otherwise there is no undo record, so the way back is here.</summary>
    [Theory]
    [InlineData(true, "Off", false)]
    [InlineData(false, "Off → On", true)]
    public void Intel_tuning_that_is_off_can_be_turned_on_when_there_is_no_undo(bool turnedOffHere, string state, bool isOffered)
    {
        var row = List.RowOfTuning(isOn: false, hasBattery: false, turnedOffHere);
        Assert.Equal(("Already set", state, Tone.Good, isOffered), (row.Group.Name, row.State, row.Tone, row.CanSelect));
        Assert.Equal(isOffered ? "on" : null, row.Change?.Invoke().After);
        Assert.False(row.IsRecommended);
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
