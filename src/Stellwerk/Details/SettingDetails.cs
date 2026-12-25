using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Settings;

namespace Stellwerk.Details;

/// <summary>What a setting changes in the registry, and what of that is still missing.</summary>
public sealed class SettingDetails(Journal journal)
{
    public IReadOnlyList<Fact> Of(SettingRule rule)
    {
        var facts = new FactSheet
        {
            { "Good to know", rule.Effect },
            { "Last change here", Describe.LastChange(journal, SettingOperation.Id, rule.Id) },
        };
        var values = rule.Compare().ToLookup(v => v.Goal.Data == v.Now.Data);
        foreach (var (goal, now) in values[false]) facts.Add(goal.Name, $"{Plain(now.Data)} → {Plain(goal.Data)}\n{goal.Key}");
        facts.Add("Already right", string.Join(", ", values[true].Select(v => v.Goal.Name)));
        return facts;
    }

    /// <summary>The content without its kind: "1" for "dword:1".</summary>
    internal static string Plain(string? data) => data is null ? "not set" : data[(data.IndexOf(':') + 1)..];
}
