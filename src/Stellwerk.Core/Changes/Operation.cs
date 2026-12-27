namespace Stellwerk.Core.Changes;

/// <summary>
/// One kind of reversible change, such as "set the start type of a service". It makes its own change items, so everything about
/// that kind sits in one class.
/// </summary>
public abstract class Operation
{
    /// <summary>Stored in every undo record, so it must never change.</summary>
    public abstract string Name { get; }

    public abstract bool NeedsAdmin(ChangeItem item);

    /// <summary>The present state, or null when it cannot be read back. Such items are undone by their own record only.</summary>
    public abstract string? Read(ChangeItem item);

    /// <summary>
    /// Notes everything undo needs, before anything is changed. Gets a whole batch, because one question can answer for all.
    /// </summary>
    public virtual void Prepare(IReadOnlyList<ChangeItem> items)
    {
        foreach (var item in items) item.Before = Read(item);
    }

    /// <summary>
    /// What an item is about, told from what it would really do. The text in an undo record is only a text, and any program can write one.
    /// </summary>
    public virtual string LabelOf(ChangeItem item) => item.Label;

    /// <summary>What became of an item, in words for the user. Several when one item stands for several things.</summary>
    public virtual IReadOnlyList<ItemResult> ResultsOf(ChangeItem item, Direction direction) =>
    [
        item.HasWorked(direction)
            ? new(NameOf(item), InShort(item, direction), Note: item.Message ?? "")
            : new(NameOf(item), Problem: item.Message ?? "Not done."),
    ];

    /// <summary>What an item is about, without what happens to it.</summary>
    protected virtual string NameOf(ChangeItem item)
    {
        const string removal = "Uninstall ";
        var label = LabelOf(item);
        return label.StartsWith(removal, StringComparison.Ordinal) ? label[removal.Length..] : label.Split(": ")[0];
    }

    /// <summary>What became of an item that worked, in a word or two. "" when there is nothing short to say.</summary>
    protected virtual string InShort(ChangeItem item, Direction direction) => StateAfter(item, direction).ToLowerInvariant();

    protected static string StateAfter(ChangeItem item, Direction direction) =>
        (direction == Direction.Apply ? item.After : item.Before) ?? "";

    /// <summary>Throws when it did not work. The message is shown to the user.</summary>
    public abstract void Apply(ChangeItem item, StepProgress progress);

    public abstract void Undo(ChangeItem item, StepProgress progress);
}

/// <summary>Hears what happens during a run. Calls come from a background thread.</summary>
public interface IRunObserver
{
    void Log(string line);

    /// <param name="step">What happens to the item right now, or "" when it is finished.</param>
    void OnStep(ChangeItem item, string step);
}

/// <summary>Lets an operation tell what it is doing with one item.</summary>
public sealed class StepProgress(ChangeItem item, IRunObserver observer)
{
    public void Log(string line) => observer.Log(line);
    public void Now(string step) => observer.OnStep(item, step);
}
