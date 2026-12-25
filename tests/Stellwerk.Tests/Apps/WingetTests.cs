using Stellwerk.Core.Apps;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Apps;

public class WingetTests
{
    [Fact]
    public void Table_is_read_by_position()
    {
        var rows = WingetTable.Parse("""
               - 
            Name              Id               Version   Verfügbar
            -------------------------------------------------------
            Blender           Blender.Blender  5.3.0     5.3.1
            War Thunder 1.0   Gaijin.WT        Unknown   1.0.3.554
            日本語アプリ      Some.App         < 1.2     2.0
            3 upgrades available.
            """);
        Assert.Equal(["Blender.Blender", "Gaijin.WT", "Some.App"], rows.Select(r => r.Id));
        Assert.Equal(new WingetRow("Blender", "Blender.Blender", "5.3.0", "5.3.1", "winget"), rows[0]);
        Assert.Equal("< 1.2", rows[2].Version);
    }

    [Fact]
    public void List_without_updates_has_no_available_column()
    {
        var row = Assert.Single(WingetTable.Parse("""
            Name    Id        Version
            -------------------------
            App     Some.App  1.0
            """));
        Assert.Equal(("1.0", "", "winget"), (row.Version, row.Available, row.Source));
    }

    /// <summary>winget's own headings, from its language files. In Korean, two of them are two words.</summary>
    [Theory]
    [InlineData("Name|Id|Version|Available|Source")]
    [InlineData("Name|ID|Version|Verfügbar|Quelle")]
    [InlineData("Nombre|Id|Versión|Disponible|Origen")]
    [InlineData("Nom|ID|Version|Disponible|Source")]
    [InlineData("Nome|Id|Versione|Disponibile|Origine")]
    [InlineData("Nome|ID|Versão|Disponível|Origem")]
    [InlineData("Имя|ИД|Версия|Доступно|Источник")]
    [InlineData("名前|ID|バージョン|利用可能|ソース")]
    [InlineData("이름|장치 ID|버전|사용 가능|원본")]
    [InlineData("名称|ID|版本|可用|源")]
    [InlineData("名稱|識別碼|版本|可用|來源")]
    public void Tables_are_read_in_every_display_language(string headings)
    {
        WingetRow[] updates = [new("Git", "Git.Git", "2.52.0", "2.52.1", "winget"), new("日本語アプリ", "a.b", "1", "2", "winget")];
        var lines = updates.Select(u => new[] { u.Name, u.Id, u.Version, u.Available, u.Source }).Prepend(headings.Split('|')).ToList();
        Assert.Equal(updates, WingetTable.Parse(Table(lines)));
        Assert.Equal(updates, WingetTable.Parse(Table(lines.ConvertAll(line => line[..4]))));      // only one source was asked
    }

    /// <summary>Drawn like winget does it: a column is as wide as its widest text on screen, plus one space.</summary>
    static string Table(List<string[]> lines)
    {
        var widths = lines[0].Select((_, n) => lines.Max(line => Width(line[n])) + 1).ToArray();
        var drawn = lines.ConvertAll(line => string.Concat(line.Select((text, n) => text + new string(' ', widths[n] - Width(text)))));
        return string.Join('\n', drawn.Prepend("").Take(2).Append(new string('-', widths.Sum())).Concat(drawn.Skip(1)));

        static int Width(string text) => text.Sum(c => c > '\u1100' ? 2 : 1);
    }

    /// <summary>Before 1.29 winget lists them even when it is asked about its own source only.</summary>
    [Fact]
    public void Programs_that_winget_does_not_know_have_no_source()
    {
        var rows = WingetTable.Parse("""
            Name    Id                   Version
            ------------------------------------
            Old     ARP\Machine\X64\Old  1.0
            Older   {10F84A36-C641}_is1  1.0
            App     Some.App             1.0
            """);
        Assert.Equal(["", "", "winget"], rows.Select(r => r.Source));
    }

    [Theory]
    [InlineData(0x8A15003A, "This operation is disabled by Group Policy", "winget reported: This .* Policy \\(0x8A15003A\\)")]
    [InlineData(0x8A150012, "The configured sources are:\n  msstore", "\"winget\" is not set up.*0x8A150012")]
    public void A_list_that_failed_is_not_an_empty_list(uint code, string output, string reason) =>
        Assert.Matches(reason, Assert.Throws<InvalidOperationException>(() => Winget.RowsOf(Result(code, output))).Message);

    [Fact]
    public void Nothing_found_is_an_empty_list()
    {
        Assert.Empty(Winget.RowsOf(Result(0, "No installed package has an available upgrade.")));
        Assert.Empty(Winget.RowsOf(Result(0x8A150014, "No installed package found matching input criteria.")));
    }

    [Fact]
    public void Progress_drawn_over_the_heading_does_not_move_the_columns()
    {
        var row = Assert.Single(WingetTable.Parse(
            "   - \r   \\ \rName Id       Version Available\n-------------------------------\nApp  Some.App 1.0     1.1\n"));
        Assert.Equal(new WingetRow("App", "Some.App", "1.0", "1.1", "winget"), row);
    }

    [Fact]
    public void Shortened_ids_are_left_out() => Assert.Empty(WingetTable.Parse("""
        Name    Id        Version
        -------------------------
        App     Some.Lon… 1.0
        """));

    [Theory]
    [InlineData("5.3.0", true)]
    [InlineData("v2.1", true)]
    [InlineData("Unknown", false)]
    [InlineData("< 1.2", false)]
    [InlineData("", false)]
    public void Knows_when_winget_is_not_sure_about_a_version(string version, bool isExact) =>
        Assert.Equal(isExact, WingetRow.IsExact(version));

    [Fact]
    public void Errors_say_what_helps_and_keep_the_code()
    {
        Assert.Matches("update themselves.*0x8A15002B", Explain(0x8A15002B, ""));
        Assert.Equal("winget reported: Something new. (0x8A15FFFF)", Explain(0x8A15FFFF, "first\nSomething new.\n -\n"));
        Assert.Equal("winget reported: no reason (0x00000001)", Explain(1, ""));
        Assert.Matches("does not accept the terms.*0x8A150046", Explain(0x8A150046, ""));
    }

    static ToolResult Result(uint code, string output) => new(unchecked((int)code), output);
    static string Explain(uint code, string output) => Winget.Explain(Result(code, output));

    [Fact]
    public void Only_pages_worth_reading_are_taken()
    {
        const string output = """
            Found A [B.A]
            Version: 2
            Publisher Support Url: https://a.test/help
            Homepage: https://a.test/
            License Url: https://a.test/l
            Release Notes Url: https://a.test/new
            Installer:
              Installer Url: https://a.test/a.msi

            """;
        Assert.Equal(
            [("Homepage", "https://a.test/"), ("Release Notes Url", "https://a.test/new")],
            Winget.ParseLinks(output.ReplaceLineEndings("\r\n")));
    }

    [Fact]
    public void Removal_is_planned_without_administrator_rights()
    {
        var removal = WingetOperation.PlanRemoval("Some.App", "App");
        Assert.Equal(("Some.App", "", "Uninstall App"), (removal.Target, removal.After, removal.Label));
        Assert.False(new WingetOperation().NeedsAdmin(removal));        // each installer asks for the rights it needs
    }
}
