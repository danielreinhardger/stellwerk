using Stellwerk.Core.Settings;

namespace Stellwerk.Tests.Settings;

public class SettingCatalogTests
{
    [Fact]
    public void Every_entry_is_complete_and_can_be_read()
    {
        Assert.Equal(SettingCatalog.Rules.Count, SettingCatalog.Rules.Select(r => r.Id).Distinct().Count());
        Assert.All(SettingCatalog.Rules, rule =>
        {
            Assert.NotEmpty(rule.Title);
            Assert.NotEmpty(rule.What);
            Assert.Equal(4, rule.Glyph.Length);
            Assert.NotEmpty(rule.Values);
            Assert.InRange(rule.Matching(), 0, rule.Values.Count);
            Assert.Equal(rule.Matching() == rule.Values.Count, rule.IsSet());
        });
    }

    [Fact]
    public void Every_value_is_a_number_below_software() => Assert.All(SettingCatalog.Rules.SelectMany(r => r.Values), value =>
    {
        Assert.Matches(@"^HK(LM|CU)\\Software\\", value.Key);
        Assert.Matches(@"^dword:\d+$", value.Data);
    });

    [Theory]
    [InlineData("end-task", false)]
    [InlineData("explorer-preload", false)]
    [InlineData("search-web", true)]        // a policy of the user, which Windows protects from the user
    [InlineData("edge-background", true)]
    public void Knows_what_needs_approval(string id, bool needsAdmin) =>
        Assert.Equal(needsAdmin, new SettingOperation().NeedsAdmin(SettingOperation.Plan(SettingCatalog.Rules.Single(r => r.Id == id))));
}
