using System.IO;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Details;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Lists;

public class AppListTests
{
    static readonly AppList List = new(new AppDetails(new Journal(Path.Combine(Path.GetTempPath(), "StellwerkTest-none"))));
    static readonly DateTime Day = new(2026, 12, 9);

    static StoreApp App(AppRule? rule, string? publisher = "Contoso") =>
        new("Notes", "Contoso.NoSuchApp_abc", "1.2.0.0", rule, publisher, Day, Folder: null);

    [Fact]
    public void An_app_nobody_judged_tells_where_it_comes_from()
    {
        var row = List.RowOf(App(rule: null));
        Assert.Equal(("Apps from the Store", $"Contoso  ·  1.2.0.0  ·  {Day:d}", false), (row.Group.Name, row.Detail, row.IsRecommended));
        Assert.Equal($"1.2.0.0  ·  {Day:d}", List.RowOf(App(rule: null, publisher: " ")).Detail);
    }

    [Fact]
    public void Recommends_only_what_can_be_brought_back() =>
        Assert.All(AppCatalog.Rules.Where(r => r.Recommended), rule => Assert.NotNull(rule.StoreId));

    [Fact]
    public void An_unwanted_app_tells_why_and_whether_it_can_come_back()
    {
        var rule = new AppRule("Contoso.NoSuchApp", "Notes", "Discontinued.", StoreId: "9N1", Recommended: true);
        var row = List.RowOf(App(rule));
        Assert.Equal(("Often unwanted", "Discontinued.", true), (row.Group.Name, row.Detail, row.IsRecommended));
        Assert.Equal("Discontinued. Windows may not be able to bring it back.", List.RowOf(App(rule with { StoreId = null })).Detail);
        Assert.False(List.RowOf(App(rule with { Recommended = false })).IsRecommended);
    }

    [Fact]
    public void Each_kind_of_app_is_removed_in_its_own_way()
    {
        var store = List.RowOf(App(rule: null));
        var program = new DesktopProgram("Editor", "Contoso", Icon: null, Folder: null, Bytes: 30 << 20, Day);
        var desktop = List.RowOf(program, new WingetRow("Editor", "Contoso.Editor", "3.1", Available: "", Source: "winget"));
        Assert.Equal(("Desktop programs", $"Contoso  ·  3.1  ·  {Day:d}", "30 MB"), (desktop.Group.Name, desktop.Detail, desktop.Meta));

        var set = List.Plan([store, desktop]);
        Assert.Equal(("Apps", "Uninstall 2 apps"), (set.Area, set.Title));
        Assert.Equal([("appx", "Contoso.NoSuchApp_abc", "", "Uninstall Notes"), ("winget", "Contoso.Editor", "", "Uninstall Editor")],
            set.Items.Select(i => (i.Op, i.Target, i.After, i.Label)));
        Assert.Equal("Uninstall Editor", List.Plan([desktop]).Title);
    }
}
