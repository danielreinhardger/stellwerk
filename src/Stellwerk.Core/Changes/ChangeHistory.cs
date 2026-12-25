namespace Stellwerk.Core.Changes;

/// <summary>Everything Stellwerk has changed, newest first, and what can be learned from it.</summary>
/// <param name="Unreadable">Files that are damaged. They are reported, never skipped in silence.</param>
public sealed record ChangeHistory(IReadOnlyList<ChangeSet> Sets, IReadOnlyList<string> Unreadable)
{
    /// <summary>
    /// The newest later change to the same target, or null. It has to be undone first, otherwise its previous state would be lost.
    /// </summary>
    public ChangeSet? Blocker(ChangeSet set)
    {
        var mine = set.Items.Where(i => i.IsActive).ToList();
        return Sets.FirstOrDefault(other => other.Id != set.Id && other.Time > set.Time && other.Undone is null
            && other.Items.Exists(theirs => theirs.IsActive && mine.Exists(theirs.Overlaps)));
    }

    /// <summary>What Stellwerk last did to each target and has not undone, by target.</summary>
    public IReadOnlyDictionary<string, ChangeItem> InForce(string operation)
    {
        var newest = new Dictionary<string, ChangeItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Sets.SelectMany(s => s.Items).Where(i => i.Op == operation && i.Status == ItemStatus.Done))
            newest.TryAdd(item.Target, item);
        return newest;
    }

    /// <summary>The last thing that happened to a target, even if it failed or was undone.</summary>
    public (ChangeSet Set, ChangeItem Item)? LastChange(string operation, string target)
    {
        foreach (var set in Sets)
            if (set.Items.Find(i => i.Status != ItemStatus.Pending && i.Touches(operation, target)) is { } item)
                return (set, item);
        return null;
    }
}
