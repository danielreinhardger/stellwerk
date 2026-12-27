using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Privacy;

/// <summary>What a check by noid-privacy has counted.</summary>
public sealed partial class NoidCheck
{
    static readonly (string Name, string InJson)[] Kinds =
        [("In place", "verified"), ("Not in place", "failed"), ("Not checked", "notChecked"), ("Not applicable", "notApplicable")];

    readonly IReadOnlyList<(string Name, int Count)> _counts;

    public NoidCheck(string json)
    {
        var result = JsonNode.Parse(json)!;
        _counts = [.. Kinds.Select(kind => (kind.Name, (int?)result[kind.InJson] ?? 0))];
    }

    /// <summary>The numbers as JSON, from what the check has written. Null when it ended without them.</summary>
    internal static string? JsonIn(string output) =>
        VerifyLine().Match(output) is { Success: true } line ? line.Groups[1].Value.Trim() : null;

    /// <summary>All of it as one sentence.</summary>
    public string Summary => string.Join(", ", _counts.Select(c => $"{c.Count} {c.Name.ToLowerInvariant()}")) + ".";

    internal IReadOnlyList<ItemResult> Results => [.. _counts.Select(c => new ItemResult(c.Name, c.Count.ToString(), Weight: c.Count))];

    [GeneratedRegex("NOID_VERIFY_JSON=(.+)")] private static partial Regex VerifyLine();
}
