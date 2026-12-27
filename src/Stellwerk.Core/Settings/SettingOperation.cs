using System.Text.Json;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Settings;

/// <summary>Target = id of the setting. Before/After = its registry values as JSON, so undo restores exactly what was there.</summary>
public sealed class SettingOperation(IReadOnlyList<SettingRule>? catalog = null) : Operation
{
    public const string Id = "setting";
    const string User = "user", NewKeys = "newKeys";
    /// <summary>In characters.</summary>
    const int LongestValue = 4096;

    readonly IReadOnlyList<SettingRule> _catalog = catalog ?? SettingCatalog.Rules;

    public static ChangeItem Plan(SettingRule rule) =>
        new() { Op = Id, Target = rule.Id, Label = rule.Title, After = Write(rule.Values) };

    /// <summary>Undo compares these texts, so their format must stay as it is.</summary>
    public static string Write(List<RegistryItem> values) => JsonSerializer.Serialize(values, RegistryJson.Default.ListRegistryItem);
    static List<RegistryItem> Parse(string text) => JsonSerializer.Deserialize(text, RegistryJson.Default.ListRegistryItem)!;

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => Parse(item.After!).Exists(v => v.NeedsAdmin);
    public override string? Read(ChangeItem item) => Write(RegistryOf(item).Now(Checked(item, item.After!)));
    public override string LabelOf(ChangeItem item) => RuleOf(item)?.Title ?? item.Label;

    /// <summary>Its states are registry values, which nobody wants to read.</summary>
    protected override string InShort(ChangeItem item, Direction direction) => direction == Direction.Apply ? "set" : "as before";

    /// <summary>The registry as the user sees it who asked for the change.</summary>
    static RegistryValues RegistryOf(ChangeItem item)
    {
        if (item.Data.GetValueOrDefault(User) is { } user) return new(Account.MustBeMine(user));
        if (Account.HasExtraRights) throw new InvalidOperationException("This does not say whose settings are meant.");
        return new();
    }

    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        base.Prepare(items);
        foreach (var item in items)
        {
            _ = Checked(item, item.Before!);        // what undo would refuse must not be replaced in the first place
            item.Data[User] = Account.Me;
            item.Data[NewKeys] = JsonSerializer.Serialize(new RegistryValues().MissingKeys(Parse(item.After!)),
                RegistryJson.Default.ListString);
        }
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        var values = Checked(item, item.After!);
        var rule = RuleOf(item)!;
        if (!values.SequenceEqual(rule.Values))
            throw new InvalidOperationException($"Stellwerk sets other values for \"{rule.Title}\", so nothing was changed.");
        Put(item, values);
        item.Message = rule.Effect;
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        Put(item, Checked(item, item.Before!));
        var created = JsonSerializer.Deserialize(item.Data.GetValueOrDefault(NewKeys) ?? "[]", RegistryJson.Default.ListString)!;
        // Longest first, so a parent is empty by the time it is looked at.
        foreach (var key in created.Where(key => IsPartOfRule(item, key)).OrderByDescending(key => key.Length))
            RegistryOf(item).RemoveIfEmpty(key);
    }

    /// <summary>The values of a state. This runs with administrator rights, so all of them have to be on the list.</summary>
    List<RegistryItem> Checked(ChangeItem item, string state)
    {
        var (values, allowed) = (Parse(state), RuleOf(item)?.Values ?? []);
        if (values.Find(v => !allowed.Exists(v.IsSameAs)) is { } other)
            throw new InvalidOperationException($"{other.Name} is not on Stellwerk's list of settings.");
        if (values.Find(v => !IsPlausible(v)) is { } odd)
            throw new InvalidOperationException($"{odd.Name} has a value that Windows does not use there, so nothing was changed.");
        return values;
    }

    /// <summary>Everything that needs administrator rights is a number. For the rest, the user could write anything there anyway.</summary>
    static bool IsPlausible(RegistryItem value) => value.Data is not { } data
        || (value.NeedsAdmin ? data.StartsWith("dword:", StringComparison.Ordinal) : data.Length <= LongestValue);

    static void Put(ChangeItem item, List<RegistryItem> values)
    {
        var registry = RegistryOf(item);
        foreach (var value in values) registry.Write(value);
        if (!registry.Now(values).SequenceEqual(values)) throw new InvalidOperationException("Windows did not accept every value.");
    }

    bool IsPartOfRule(ChangeItem item, string key) =>
        RuleOf(item)?.Values.Exists(v => v.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase)) == true;

    SettingRule? RuleOf(ChangeItem item) => _catalog.FirstOrDefault(r => r.Id == item.Target);
}
