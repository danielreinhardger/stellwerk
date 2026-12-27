using Stellwerk.Core.Apps;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Topics;

namespace Stellwerk.Tests.Topics;

public class TopicCatalogTests
{
    /// <summary>A wrong name would only be left out, and nobody would notice.</summary>
    [Fact]
    public void Every_part_is_on_its_own_list() => Assert.All(TopicCatalog.Topics, topic =>
    {
        Assert.All(topic.Apps, app => Assert.NotNull(AppCatalog.RuleFor(app)));
        Assert.All(topic.Services, name => Assert.Equal(StartType.Disabled, ServiceCatalog.Default.RuleFor(name)?.Target));
        Assert.All(topic.Settings, id => Assert.Single(SettingCatalog.Rules, rule => rule.Id == id));
        Assert.All(topic.Tasks, path => Assert.Matches(@"^\\Microsoft\\(\w[^\\]*\\)+[^\\]+$", path));
    });

    [Fact]
    public void Every_topic_is_complete()
    {
        Assert.Equal(["telemetry", "phone-contacts", "location", "onedrive"], TopicCatalog.Topics.Select(t => t.Id));
        Assert.All(TopicCatalog.Topics, topic =>
        {
            Assert.NotEmpty(topic.Settings);
            Assert.EndsWith(".", topic.What);
            Assert.EndsWith(".", topic.Lose);
            Assert.Equal(4, topic.Glyph.Length);
        });
    }

    /// <summary>These look related, but updates, licences and error reports need them.</summary>
    [Theory]
    [InlineData(@"\Microsoft\Windows\WindowsUpdate\Scheduled Start")]
    [InlineData(@"\Microsoft\Windows\UpdateOrchestrator\Schedule Scan")]
    [InlineData(@"\Microsoft\Windows\PI\Secure-Boot-Update")]
    [InlineData(@"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan")]
    public void Tasks_that_keep_Windows_safe_are_not_on_the_list(string path) => Assert.False(TopicCatalog.HasTask(path));

    [Fact]
    public void Reading_this_PC_finds_parts_and_changes_nothing()
    {
        var topics = TopicCatalog.Topics;
        var parts = topics.Select(topic => TopicReport.Read(topic, [], [])).ToList();
        Assert.All(parts, found => Assert.NotEmpty(found));
        Assert.DoesNotContain(parts[0], part => part.Kind == PartKind.App);
        Assert.All(parts.SelectMany(p => p), part => Assert.NotEmpty(part.Plan().Label));
    }

    [Fact]
    public void Only_apps_of_the_topic_are_uninstalled()
    {
        var topic = TopicCatalog.Topics.Single(t => t.Id == "phone-contacts");
        StoreApp App(string name) => new(name, name + "_8wekyb3d8bbwe", "1.0", AppCatalog.RuleFor(name), null, null, null);
        StoreApp[] installed = [App("Microsoft.YourPhone"), App("Microsoft.OutlookForWindows"), App("Contoso.Phone")];
        var apps = TopicReport.Read(topic, installed, ["Microsoft OneDrive"])
            .Where(part => part.Kind == PartKind.App).ToList();
        var app = Assert.Single(apps);
        Assert.Equal(("Microsoft.YourPhone", false, "appx"), (app.Title, app.IsOff, app.Plan().Op));
    }

    [Fact]
    public void OneDrive_is_a_desktop_program_and_goes_through_winget()
    {
        var topic = TopicCatalog.Topics.Single(t => t.Id == "onedrive");
        Assert.DoesNotContain(TopicReport.Read(topic, [], ["Contoso"]), part => part.Kind == PartKind.App);
        var app = TopicReport.Read(topic, [], ["Contoso", "Microsoft OneDrive"]).Single(part => part.Kind == PartKind.App);
        var item = app.Plan();
        Assert.Equal(("OneDrive", "winget", OneDrive.WingetId, ""), (app.Title, item.Op, item.Target, item.After));
    }
}
