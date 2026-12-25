using System.Security.Principal;
using System.Text.Json;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Settings;

/// <summary>Target = id of the setting. Before/After = its registry values as JSON, so undo restores exactly what was there.</summary>
public sealed class SettingOperation(IReadOnlyList<SettingRule>? catalog = null) : Operation
{
    public const string Id = "setting";
    const string User = "user", NewKeys = "newKeys";

    readonly IReadOnlyList<SettingRule> _catalog = catalog ?? SettingCatalog.Rules;

    public static ChangeItem Plan(SettingRule rule) =>
        new() { Op = Id, Target = rule.Id, Label = rule.Title, After = Write(rule.Values) };

    /// <summary>Undo compares these texts, so their format must stay as it is.</summary>
    public static string Write(List<RegistryItem> values) => JsonSerializer.Serialize(values);
    static List<RegistryItem> Parse(string text) => JsonSerializer.Deserialize<List<RegistryItem>>(text)!;

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => Parse(item.After!).Exists(v => v.NeedsAdmin);
    public override string? Read(ChangeItem item) => Write(RegistryOf(item).Now(Parse(item.After!)));

    /// <summary>The registry as the user sees it who asked for the change.</summary>
    static RegistryValues RegistryOf(ChangeItem item)
    {
        var user = item.Data.GetValueOrDefault(User);
        if (user is not null) _ = new SecurityIdentifier(user);     // refuses anything that is no user id
        return new(user);
    }

    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        base.Prepare(items);
        foreach (var item in items)
        {
            item.Data[User] = RegistryValues.Me;
            item.Data[NewKeys] = JsonSerializer.Serialize(new RegistryValues().MissingKeys(Parse(item.After!)));
        }
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        Put(item, item.After!);
        item.Message = RuleOf(item)!.Effect;
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        Put(item, item.Before!);
        var created = JsonSerializer.Deserialize<List<string>>(item.Data.GetValueOrDefault(NewKeys) ?? "[]")!;
        // Longest first, so a parent is empty by the time it is looked at.
        foreach (var key in created.Where(key => IsPartOfRule(item, key)).OrderByDescending(key => key.Length))
            RegistryOf(item).RemoveIfEmpty(key);
    }

    /// <summary>Runs with administrator rights, so it only ever touches values from the list.</summary>
    void Put(ChangeItem item, string state)
    {
        var (values, allowed, registry) = (Parse(state), RuleOf(item)?.Values ?? [], RegistryOf(item));
        if (values.Find(v => !allowed.Exists(v.IsSameAs)) is { } other)
            throw new InvalidOperationException($"{other.Name} is not on Stellwerk's list of settings.");
        foreach (var value in values) registry.Write(value);
        if (!registry.Now(values).SequenceEqual(values)) throw new InvalidOperationException("Windows did not accept every value.");
    }

    bool IsPartOfRule(ChangeItem item, string key) =>
        RuleOf(item)?.Values.Exists(v => v.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase)) == true;

    SettingRule? RuleOf(ChangeItem item) => _catalog.FirstOrDefault(r => r.Id == item.Target);
}
