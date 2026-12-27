using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Privacy;

/// <summary>How much of one part of noid-privacy is in place.</summary>
/// <param name="Id">Which <see cref="NoidModule"/> it is.</param>
/// <param name="Different">The names of the settings that have another value.</param>
/// <param name="Unknown">How many could not be checked, mostly because noid-privacy only notes a choice when it applies the part.</param>
public sealed record NoidPartCheck(string Id, int InPlace, IReadOnlyList<string> Different, int Unknown)
{
    const double Nearly = 0.9;

    /// <summary>All settings that this PC could have and nobody has left out on purpose.</summary>
    [JsonIgnore] public int Wanted => InPlace + Different.Count + Unknown;
    [JsonIgnore] public bool IsComplete => InPlace > 0 && InPlace == Wanted;

    /// <summary>
    /// Windows comes with some of these settings, so a part only counts when nearly all are in place. Not all of them, because an update
    /// can reset a few, and some never take effect on a PC.
    /// </summary>
    [JsonIgnore] public bool IsSetUp => InPlace > 0 && InPlace >= Nearly * Wanted;

    [JsonIgnore] public string State => IsComplete ? "in place" : InPlace == 0 ? "not set up" : $"{InPlace} of {Wanted} in place";
}

/// <summary>What a check by noid-privacy has found.</summary>
/// <param name="Time">In UTC. It also tells one check from another.</param>
/// <param name="PrivacyLevel">Which level the part Privacy has. Null when noid-privacy does not know.</param>
public sealed record NoidCheck(DateTime Time, string? PrivacyLevel, IReadOnlyList<NoidPartCheck> Parts)
{
    const int LongestName = 80;
    /// <summary>What the export calls a setting depends on its area.</summary>
    static readonly string[] Names = ["Setting", "Policy", "Rule", "Check", "Name"];

    /// <summary>All of it as one sentence.</summary>
    [JsonIgnore] public string Summary => $"{Parts.Sum(part => part.InPlace)} of {Parts.Sum(part => part.Wanted)} settings are in place.";

    [JsonIgnore] internal IReadOnlyList<ItemResult> Results => [.. Parts.Select(part => new ItemResult(Noid.TitleOf(part.Id), part.State))];

    /// <summary>Null when the check does not know this part.</summary>
    public NoidPartCheck? Of(string id) => Parts.FirstOrDefault(part => part.Id == id);

    /// <param name="export">What the check of noid-privacy writes to a file.</param>
    internal static NoidCheck In(string export, DateTime time)
    {
        var found = JsonNode.Parse(export);
        var areas = List(found?["AllSettings"]).ToLookup(area => PartWith((string?)area["Category"]));
        return new(time, (string?)found?["PrivacyMode"], [.. Noid.Modules.Select(module => Sum(module.Id, [.. areas[module.Id]]))]);
    }

    /// <summary>The security baseline is checked in three areas, every other part in one.</summary>
    static string? PartWith(string? area) => area is "Registry" or "SecurityTemplate" or "AuditPolicies" ? "SecurityBaseline" : area;

    static NoidPartCheck Sum(string id, IReadOnlyList<JsonNode> areas)
    {
        if (areas.Count == 0) throw new InvalidDataException($"The check says nothing about {Noid.TitleOf(id)}.");
        return new(id, Total("Passed"), [.. areas.SelectMany(area => List(area["FailedDetails"])).Select(NameOf)],
            Total("NotChecked") - Total("NotCheckedDeliberate"));

        int Total(string count) => areas.Sum(area => (int?)area[count] ?? 0);
    }

    /// <summary>PowerShell writes a list with one entry as that entry.</summary>
    static IEnumerable<JsonNode> List(JsonNode? node) => node switch
    {
        JsonArray several => several.OfType<JsonNode>(),
        JsonObject single => [single],
        _ => [],
    };

    static string NameOf(JsonNode setting)
    {
        var name = Names.Select(property => (string?)setting[property]).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)) ?? "?";
        return name.Length <= LongestName ? name : name[..LongestName].TrimEnd() + "…";
    }
}
