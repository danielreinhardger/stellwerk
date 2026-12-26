using System.Text.Json.Serialization;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Settings;

/// <summary>A Windows setting and the registry values that make it up.</summary>
/// <param name="Effect">When it takes effect, or what else shows.</param>
public sealed record SettingRule(string Id, string Title, string What, string Group, string Glyph, List<RegistryItem> Values,
    string? Effect = null, bool Recommended = false)
{
    /// <summary>Each value as it should be and as it is.</summary>
    public IEnumerable<(RegistryItem Goal, RegistryItem Now)> Compare() => Values.Zip(new RegistryValues().Now(Values));

    /// <summary>How many of the values are as they should be.</summary>
    public int Matching() => Compare().Count(v => v.Goal.Data == v.Now.Data);

    public bool IsSet() => Matching() == Values.Count;

    /// <summary>True when somebody else, such as a company or another tool, has set one of its policies differently.</summary>
    public bool ReplacesPolicy() => Compare().Any(v => v.Goal.IsPolicy && v.Now.Data is not null && v.Now.Data != v.Goal.Data);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<SettingRule>))]
sealed partial class SettingsJson : JsonSerializerContext;

/// <summary>Never remove an entry from settings.json: undo needs it.</summary>
public static class SettingCatalog
{
    public static IReadOnlyList<SettingRule> Rules { get; } = Json.Resource("settings.json", SettingsJson.Default.ListSettingRule);

    /// <summary>Settings that Stellwerk made and something else has changed since.</summary>
    public static List<SettingRule> ChangedBack(ChangeHistory history)
    {
        var inForce = history.InForce(SettingOperation.Id);
        return [.. Rules.Where(r => inForce.ContainsKey(r.Id) && !r.IsSet())];
    }
}
