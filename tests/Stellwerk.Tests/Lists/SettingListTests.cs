using System.IO;
using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Settings;
using Stellwerk.Details;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Lists;

public class SettingListTests
{
    static readonly Journal NoHistory = new(Path.Combine(Path.GetTempPath(), "StellwerkTest-none"));
    static readonly SettingList List = new(NoHistory, new SettingDetails(NoHistory));
    static readonly SettingRule Rule = new("quiet", "Quiet", "Less noise.", "Search and tips", "E721",
        [new(@"HKCU\Software\A", "One", "dword:1"), new(@"HKCU\Software\A", "Two", "dword:0")], Recommended: true);

    [Theory]
    [InlineData(0, false, "Search and tips", "Not set", Tone.None)]
    [InlineData(1, false, "Search and tips", "1 of 2 set", Tone.None)]
    [InlineData(1, true, "Changed back", "1 of 2 set", Tone.Warn)]
    [InlineData(2, false, "Already set", "Set", Tone.Good)]
    public void The_state_follows_from_how_many_values_are_right(int matching, bool wasChangedBack, string group, string state, Tone tone)
    {
        var row = List.RowOf(Rule, matching, wasChangedBack);
        Assert.Equal((group, state, tone), (row.Group.Name, row.State, row.Tone));
        Assert.Equal(matching < 2, row.CanSelect);
        Assert.Equal(matching < 2, row.IsRecommended);
        Assert.Equal(("Quiet", "Less noise.", Glyphs.Search), (row.Title, row.Detail, row.Glyph));
    }

    [Fact]
    public void What_somebody_else_has_decided_is_not_recommended()
    {
        var row = List.RowOf(Rule, matching: 0, wasChangedBack: false, replacesPolicy: true);
        Assert.Equal(("Less noise. Replaces a policy that something else has set.", false), (row.Detail, row.IsRecommended));
        var managed = new SettingList(NoHistory, new SettingDetails(NoHistory), isManaged: true);
        Assert.False(managed.RowOf(Rule, matching: 0, wasChangedBack: false).IsRecommended);
    }

    [Fact]
    public void The_change_set_writes_every_value()
    {
        var row = List.RowOf(Rule, matching: 0, wasChangedBack: false);
        var set = List.Plan([row]);
        Assert.Equal(("Windows settings", "Change 1 Windows setting"), (set.Area, set.Title));
        var item = Assert.Single(set.Items);
        Assert.Equal((SettingOperation.Id, "quiet", SettingOperation.Write(Rule.Values)), (item.Op, item.Target, item.After));
        Assert.Equal("Change 2 Windows settings", List.Plan([row, row]).Title);
    }

    [Fact]
    public async Task Every_setting_belongs_to_a_group_of_the_page()
    {
        var found = new Collector();
        await List.LoadAsync(found);        // only reads
        Assert.Equal(SettingCatalog.Rules.Count, found.Rows.Count);
        Assert.All(found.Rows, row => Assert.Contains(row.Group, List.Groups));
        Assert.Equal(List.Groups.Count, List.Groups.Distinct().Count());
    }
}
