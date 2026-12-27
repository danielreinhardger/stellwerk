using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Privacy;

/// <summary>What became of one part of noid-privacy in a run.</summary>
/// <param name="Settings">How many it has set.</param>
public sealed record NoidPart(string Title, int Settings, bool Worked);

/// <summary>What noid-privacy itself says about a run, in the line that it writes for other programs.</summary>
public sealed partial class NoidReport
{
    readonly JsonNode? _parts;

    NoidReport(string? status, JsonNode? parts) => (Status, _parts, Parts) = (status, parts, Read(parts));

    public string? Status { get; }
    public IReadOnlyList<NoidPart> Parts { get; }
    public IEnumerable<NoidPart> Missing => Parts.Where(part => !part.Worked);

    /// <summary>An empty report when the output has none.</summary>
    public static NoidReport In(string output)
    {
        if (ResultLine().Match(output) is not { Success: true } line) return new(null, null);
        var report = JsonNode.Parse(line.Groups[1].Value);
        return new((string?)report?["status"], report?["modules"]);
    }

    /// <summary>The parts as text for an undo record. Null when there are none.</summary>
    internal string? PartsAsText => _parts?.ToJsonString();

    /// <summary>Any program can write an undo record, so anything unexpected counts as nothing.</summary>
    internal static IReadOnlyList<NoidPart> PartsIn(string? text)
    {
        if (text is null) return [];
        try { return Read(JsonNode.Parse(text)); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { return []; }
    }

    static IReadOnlyList<NoidPart> Read(JsonNode? parts) => [.. (parts as JsonArray ?? []).Select(PartIn)];

    static NoidPart PartIn(JsonNode? part, int position)
    {
        var id = (string?)part?["name"];
        var title = Noid.Modules.FirstOrDefault(known => known.Id == id)?.Title ?? id ?? $"Part {position + 1}";
        return new(title, (int?)part?["appliedCount"] ?? 0, (bool?)part?["success"] == true);
    }

    internal static ItemResult ResultOf(NoidPart part) => part.Worked
        ? new(part.Title, part.Settings == 1 ? "1 setting" : $"{part.Settings} settings")
        : new(part.Title, Problem: "Not applied. The log says why.");

    [GeneratedRegex("NOID_RESULT_JSON=(.+)")] private static partial Regex ResultLine();
}
