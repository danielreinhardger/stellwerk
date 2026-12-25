using System.Text;
using System.Text.RegularExpressions;

namespace Stellwerk.Core.Apps;

/// <param name="Source">"winget", or "" for programs that winget does not know.</param>
public sealed record WingetRow(string Name, string Id, string Version, string Available, string Source)
{
    /// <summary>winget shows "Unknown" or "&lt; 1.2" when it cannot tell the version.</summary>
    public static bool IsExact(string version) => char.IsAsciiDigit(version.TrimStart('v', 'V').FirstOrDefault());
}

/// <summary>
/// Reads winget's fixed-width tables by column position, so it works in every display language.
/// Columns: Name, Id, Version, [Available], [Source]. winget leaves out empty columns, and Source when it asks only one, which
/// callers must do. Otherwise a fourth column could be either.
/// </summary>
static partial class WingetTable
{
    const int FewestColumns = 3, WithAvailable = 4;

    public static List<WingetRow> Parse(string output)
    {
        var rows = new List<WingetRow>();
        int[]? columns = null;
        var previous = "";
        foreach (var line in output.Replace("\r\n", "\n").Split('\n').Select(AsShown))
        {
            if (Ruler().IsMatch(line)) columns = [.. Heading().Matches(previous).Select(m => WidthOf(previous[..m.Index]))];
            else if (string.IsNullOrWhiteSpace(line)) columns = null;
            else if (columns?.Length >= FewestColumns && Row(line, columns) is { } row) rows.Add(row);
            previous = line;
        }
        return rows;
    }

    static WingetRow? Row(string line, int[] columns)
    {
        var (id, version) = (Cell(1), Cell(2));
        if (id.Length == 0 || version.Length == 0 || id.Contains(' ') || id.EndsWith('…')) return null;
        return new(Cell(0), id, version,
            Available: columns.Length >= WithAvailable ? Cell(3) : "",
            Source: IsFromWinget(id) ? Winget.Source : "");

        string Cell(int n) => Slice(line, columns[n], n + 1 < columns.Length ? columns[n + 1] : int.MaxValue).Trim();
    }

    /// <summary>
    /// winget's own ids look like "Publisher.Program". Other programs have one that winget made up, such as "ARP\Machine\X64\Program".
    /// </summary>
    static bool IsFromWinget(string id) => id.Contains('.') && !id.Contains('\\');

    /// <summary>winget draws its progress over the same line. Only what comes last stays visible.</summary>
    static string AsShown(string line) => line[(line.LastIndexOf('\r') + 1)..];

    /// <summary>The part between two positions on screen, where East Asian characters take two places.</summary>
    static string Slice(string line, int from, int to)
    {
        var (position, part) = (0, new StringBuilder());
        foreach (var c in line)
        {
            if (position >= from && position < to) part.Append(c);
            position += WidthOf(c);
        }
        return part.ToString();
    }

    static int WidthOf(string text) => text.Sum(WidthOf);
    static int WidthOf(char c) => IsWide(c) ? 2 : 1;
    static bool IsWide(char c) => c is >= '\u1100' and <= '\u115F' or >= '\u2E80' and <= '\uA4CF' or >= '\uAC00' and <= '\uD7A3'
        or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFF60';

    [GeneratedRegex(@"^-{10,}\s*$")] private static partial Regex Ruler();
    /// <summary>One word in every language of winget, except for "Id" and "Available" in Korean.</summary>
    [GeneratedRegex(@"장치 ID|사용 가능|\S+")] private static partial Regex Heading();
}
