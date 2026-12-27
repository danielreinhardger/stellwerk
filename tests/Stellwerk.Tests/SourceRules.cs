using System.Text.RegularExpressions;
using Stellwerk.Core;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests;

/// <summary>Holds the source code to what docs/architecture.md promises.</summary>
public partial class SourceRules
{
    const string Core = "src/Stellwerk.Core", Architecture = "docs/architecture.md";
    const int LongestLine = 140;

    /// <summary>Which parts of the library each part may use, from the table "Who may use whom".</summary>
    static readonly Dictionary<string, string[]> MayUse = ReadTable(SourceTree.Read(Architecture));

    /// <summary>Which types each part has. Names like "Services.X" only count as a use when X is one of them.</summary>
    static readonly ILookup<string, string> Types = typeof(Operations).Assembly.GetTypes()
        .Where(t => t.Namespace?.StartsWith("Stellwerk.Core.") == true && !t.IsNested)
        .ToLookup(t => t.Namespace!["Stellwerk.Core.".Length..], t => t.Name);

    static Dictionary<string, string[]> ReadTable(string document)
    {
        var allowed = new Dictionary<string, string[]>();
        var rows = document.ReplaceLineEndings("\n").Split('\n').SkipWhile(line => !TableHeading().IsMatch(line))
            .Skip(2).TakeWhile(line => line.StartsWith('|'));
        foreach (var row in rows)
        {
            var cells = row.Trim('|').Split('|', StringSplitOptions.TrimEntries);
            string[] uses = cells[1] switch
            {
                "nothing" => [],
                "all of the above" => [.. allowed.Keys],
                var parts => parts.Split(", "),
            };
            foreach (var part in cells[0].Split(", ")) allowed.Add(part, uses);
        }
        return allowed;
    }

    [GeneratedRegex(@"^\| Part \| May use \|$")] private static partial Regex TableHeading();

    /// <summary>"using Stellwerk.Core.X;", "Stellwerk.Core.X.Type" and the short forms "Core.X.Type" and "X.Type".</summary>
    static IEnumerable<string> PartsUsedIn(string line)
    {
        if (line.TrimStart().StartsWith("//")) return [];
        var full = FullName().Matches(line).Select(m => m.Groups[1].Value);
        var shortened = ShortName().Matches(line)
            .Where(m => Types[m.Groups[1].Value].Contains(m.Groups[2].Value))
            .Select(m => m.Groups[1].Value);
        return full.Concat(shortened).Where(MayUse.ContainsKey).Distinct();
    }

    [GeneratedRegex(@"\bStellwerk\.Core\.(\w+)")] private static partial Regex FullName();
    [GeneratedRegex(@"(?<![\w.])(?:Core\.)?(\w+)\.(\w+)")] private static partial Regex ShortName();

    /// <summary>The folder below the library, or "" for a file that stands above all parts.</summary>
    static string PartOf(SourceLine line) => line.Path[(Core.Length + 1)..].Split('/') is [var part, _, ..] ? part : "";

    [Fact]
    public void Parts_only_use_the_parts_below_them()
    {
        var broken =
            from line in SourceTree.Lines(Core, ".cs")
            let part = PartOf(line)
            where part != ""
            from used in PartsUsedIn(line.Text)
            where used != part && !MayUse[part].Contains(used)
            select $"{part} may not use {used}. {line}";
        AssertNone(broken);
    }

    [Fact]
    public void Every_part_is_in_the_table_and_named_like_its_folder()
    {
        var lines = SourceTree.Lines(Core, ".cs").ToList();
        Assert.Equal(MayUse.Keys.Order(), lines.Select(PartOf).Where(part => part != "").Distinct().Order());

        var misplaced =
            from line in lines
            where line.Text.StartsWith("namespace ")
            let expected = PartOf(line) is { Length: > 0 } part ? $"namespace Stellwerk.Core.{part};" : "namespace Stellwerk.Core;"
            where line.Text != expected
            select $"Expected \"{expected}\". {line}";
        AssertNone(misplaced);
    }

    [Fact]
    public void No_line_is_too_long()
    {
        var tooLong =
            from folder in new[] { "src", "tests" }
            from line in SourceTree.Lines(folder, ".cs", ".xaml")
            where line.Text.Length > LongestLine
            select $"{line.Text.Length} columns. {line}";
        AssertNone(tooLong);
    }

    /// <summary>
    /// The native program cannot hand every kind of list to the window, and the compiler does not say so here (Stellwerk.csproj). A list
    /// therefore goes through Show.List, or it is an ObservableCollection that Show.cs names.
    /// </summary>
    [Fact]
    public void Every_list_reaches_the_window_in_a_form_it_understands()
    {
        var known = NamedList().Matches(SourceTree.Read("src/Stellwerk/Common/Show.cs")).Select(m => m.Groups[1].Value).ToHashSet();
        var named = SourceTree.Lines("src/Stellwerk", ".cs")
            .Select(line => ListProperty().Match(line.Text))
            .Where(m => m.Success && known.Contains(m.Groups[1].Value))
            .Select(m => m.Groups[2].Value)
            .ToHashSet();
        var broken =
            from line in SourceTree.Lines("src/Stellwerk", ".xaml", ".cs")
            where ListGoesToWindow().Match(line.Text) is { Success: true } m
                && !m.Groups[1].Value.Contains("Show.List(")
                && !m.Groups[1].Value.Contains("ListPage.Filled(")      // which calls Show.List
                && !named.Contains(LastName().Match(m.Groups[1].Value).Value)
            select line.ToString();
        AssertNone(broken);
        Assert.NotEmpty(named);
    }

    [GeneratedRegex(@"typeof\(ObservableCollection<(\w+)>\)")] private static partial Regex NamedList();
    [GeneratedRegex(@"ObservableCollection<(\w+)> (\w+) \{ get; \} = \[\]")] private static partial Regex ListProperty();
    [GeneratedRegex(@"ItemsSource\s*=\s*(?:""\{x:Bind )?([^,}"";]+(?:\([^""]*\))?)")] private static partial Regex ListGoesToWindow();
    [GeneratedRegex(@"\w+$")] private static partial Regex LastName();

    /// <summary>
    /// When a value becomes null, the compiler for pages leaves out the function that should hear about it, and says nothing. A row that is
    /// used again for an app without a picture then keeps the picture of another one. With a FallbackValue it works.
    /// </summary>
    [Fact]
    public void Functions_that_expect_null_have_a_fallback()
    {
        var broken =
            from line in SourceTree.Lines("src/Stellwerk", ".xaml")
            from Match call in CallWithNull().Matches(line.Text)
            where call.Value.Contains("Mode=OneWay") && !call.Value.Contains("FallbackValue=")
            select line.ToString();
        AssertNone(broken);
    }

    [GeneratedRegex(@"\{x:Bind \w+:\w+\.(IsThere|Thing|NoThing|Image|List|HasDetails|BelowTitle)\([^)]*\)[^{}]*(\{x:Null\})?\}")]
    private static partial Regex CallWithNull();

    /// <summary>x:Load finds its element by name, and in the rows of an ItemsControl it finds none. The element then never shows.</summary>
    [Fact]
    public void Rows_of_an_ItemsControl_load_nothing_later()
    {
        var broken =
            from path in SourceTree.Lines("src/Stellwerk", ".xaml").Select(line => line.Path).Distinct()
            let page = SourceTree.Read(path)
            from Match list in SimpleList().Matches(page)
            from Match template in Template().Matches(page)
            where template.Groups[1].Value == list.Groups[1].Value && template.Value.Contains("x:Load=")
            select $"{template.Groups[1].Value} in {path}";
        AssertNone(broken);
        Assert.Contains(SourceTree.Lines("src/Stellwerk", ".xaml"), line => line.Text.Contains("<ItemsControl "));
    }

    [GeneratedRegex(@"<ItemsControl\b[^>]*ItemTemplate=""\{StaticResource (\w+)\}""")] private static partial Regex SimpleList();
    [GeneratedRegex(@"<DataTemplate x:Key=""(\w+)"".*?</DataTemplate>", RegexOptions.Singleline)] private static partial Regex Template();

    /// <summary>Those of WinUI take 0.45 MB each, and lists are long. RowCheckBox looks the same.</summary>
    [Fact]
    public void Pages_have_the_lean_check_box() =>
        AssertNone(from line in SourceTree.Lines("src/Stellwerk", ".xaml") where line.Text.Contains("<CheckBox") select line.ToString());

    /// <summary>
    /// Each of these makes the program 1 to 2 MB larger as soon as one line uses it, and nothing says so. What there is instead:
    /// a GeneratedRegex, WebFile, and the text itself.
    /// </summary>
    [Fact]
    public void Large_libraries_stay_out()
    {
        var broken =
            from line in SourceTree.Lines("src", ".cs")
            where !line.Text.TrimStart().StartsWith("//") && LargeLibrary().IsMatch(line.Text)
            select line.ToString();
        AssertNone(broken);
    }

    [GeneratedRegex(@"\bSystem\.Xml\b|\bSystem\.Net\.Http\b|\bHttpClient\b|\bnew Regex\(|\bRegex\.(IsMatch|Match|Matches|Replace|Split)\(")]
    private static partial Regex LargeLibrary();

    /// <summary>Assert.Empty shortens long texts, and here the file and the line are what matters.</summary>
    static void AssertNone(IEnumerable<string> problems)
    {
        var all = string.Join(Environment.NewLine, problems);
        Assert.True(all == "", Environment.NewLine + all);
    }

    [Fact]
    public void The_table_is_understood()
    {
        Assert.Empty(MayUse["Common"]);
        Assert.Equal(["Common"], MayUse["Pc"]);
        Assert.Equal(["Common", "Pc", "Changes"], MayUse["Apps"]);
        Assert.Equal(MayUse.Keys.Where(part => part is not ("Running" or "Topics")), MayUse["Running"]);
        Assert.Equal([.. MayUse["Running"], "Running"], MayUse["Topics"]);
    }

    [Theory]
    [InlineData("using Stellwerk.Core.Running;", "Running")]
    [InlineData("using Table = Stellwerk.Core.Pc.ProcessTable;", "Pc")]
    [InlineData("    var rows = Apps.Winget.Upgrades();", "Apps")]
    [InlineData("    var rows = Core.Apps.Winget.Upgrades();", "Apps")]
    [InlineData("    var count = load.Services.Count + Services.Count;", null)]     // a property that is called like a part
    [InlineData("    /// See Stellwerk.Core.Running.", null)]
    [InlineData("using System.Text;", null)]
    public void Uses_are_recognised(string line, string? part) =>
        Assert.Equal(part is null ? [] : [part], PartsUsedIn(line));
}
