using Stellwerk.Core.Apps;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Apps;

public class StoreAppTests : TemporaryFolder
{
    [Fact]
    public void Programs_are_traced_to_their_package()
    {
        const string folder = "Microsoft.SecHealthUI_1000.1.2.0_x64__8wekyb3d8bbwe";
        var package = StorePackage.OfFile($@"C:\Program Files\WindowsApps\{folder}\SecHealthUI.exe");
        Assert.Equal(new StorePackage("Microsoft.SecHealthUI", "Microsoft.SecHealthUI_8wekyb3d8bbwe"), package);
        Assert.Equal(package!.Name, StorePackage.NameOf(package.Family));
        Assert.True(AppCatalog.IsProtected(package.Name));
    }

    [Fact]
    public void Apps_on_another_drive_are_recognised_too() => Assert.Equal("Contoso.Game_abc",
        StorePackage.OfFile(@"D:\WindowsApps\Contoso.Game_1.0.0.0_x64__abc\game.exe")?.Family);

    [Theory]
    [InlineData(@"C:\Program Files\Blender\blender.exe")]
    [InlineData(@"C:\Users\me\AppData\Local\Microsoft\WindowsApps\winget.exe")]
    [InlineData(@"C:\Program Files\WindowsApps")]
    [InlineData(@"C:\Users\me\WindowsApps\Microsoft.SecHealthUI_1.0_x64__8wekyb3d8bbwe\x.exe")]     // anyone can call a folder that
    [InlineData(@"C:\WindowsApps\Microsoft.SecHealthUI_1.0_x64__8wekyb3d8bbwe\x.exe")]
    [InlineData(@"D:\x\WindowsApps\Microsoft.SecHealthUI_1.0_x64__8wekyb3d8bbwe\x.exe")]
    public void Other_programs_have_no_package(string path) => Assert.Null(StorePackage.OfFile(path));

    [Theory]
    [InlineData("Microsoft.HEIFImageExtension", true)]
    [InlineData("Microsoft.WebMediaExtensions", true)]
    [InlineData("microsoft.windowsstore", true)]
    [InlineData("Microsoft.BingNews", false)]
    [InlineData("SpotifyAB.SpotifyMusic", false)]
    public void Parts_that_carry_something_else_are_protected(string package, bool isProtected) =>
        Assert.Equal(isProtected, AppCatalog.IsProtected(package));

    [Fact]
    public void Every_app_is_on_the_list_once_and_explained()
    {
        Assert.Equal(AppCatalog.Rules.Count, AppCatalog.Rules.Select(r => r.Package).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(AppCatalog.Rules, rule =>
        {
            Assert.NotEmpty(rule.Label);
            Assert.NotEmpty(rule.Why);
        });
        Assert.Equal("News", AppCatalog.RuleFor("microsoft.bingnews")?.Label);
        Assert.Null(AppCatalog.RuleFor("SpotifyAB.SpotifyMusic"));
    }

    [Fact]
    public void Removal_notes_where_to_get_the_app_back()
    {
        var known = StoreAppOperation.PlanRemoval(App(new("Some.App", "App", "", StoreId: "9NBLGG")));
        Assert.Equal(("Some.App_123", "", "Uninstall App"), (known.Target, known.After, known.Label));
        Assert.Equal("9NBLGG", Assert.Single(known.Data).Value);
        Assert.Empty(StoreAppOperation.PlanRemoval(App(new("Some.App", "App", "", StoreId: null))).Data);
        Assert.Empty(StoreAppOperation.PlanRemoval(App(rule: null)).Data);
        Assert.False(new StoreAppOperation().NeedsAdmin(known));        // apps belong to the user, not to the elevated account
    }

    static StoreApp App(AppRule? rule) => new("App", "Some.App_123", "1.0", rule, Publisher: null, Installed: null, Folder: null);

    [Fact]
    public void Size_counts_all_files_below_the_folder()
    {
        Write("a.txt", "123");
        Write(@"deep\down\b.txt", "45");
        Assert.Equal(5, StoreApps.SizeOf(Folder));
        Assert.Equal(0, StoreApps.SizeOf(In("missing")));
        Assert.Equal(0, StoreApps.SizeOf(null));
    }
}
