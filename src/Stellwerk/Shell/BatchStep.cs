using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>An entry on a page that shows how far Stellwerk is with it.</summary>
public interface IBatchRow
{
    string Title { get; }
    void Show(Phase phase, string state);
}

/// <summary>One change of a batch, together with what stands for it in the window.</summary>
/// <param name="Shown">How the question before the batch showed it. Null when there was none.</param>
/// <param name="Row">The row of the page that shows how far it is. Null when no page does.</param>
sealed record BatchStep(ChangeItem Item, Entry? Shown = null, IBatchRow? Row = null)
{
    public string Name => Row?.Title ?? Shown?.Title ?? Item.Label;

    /// <param name="shown">Only counts when there is one per item. Some questions show something else, such as its parts.</param>
    public static IReadOnlyList<BatchStep> Of(IReadOnlyList<ChangeItem> items, IReadOnlyList<Entry>? shown = null,
        IReadOnlyList<IBatchRow>? rows = null)
    {
        if (shown?.Count != items.Count) shown = null;
        return [.. items.Select((item, at) => new BatchStep(item, shown?[at], rows?[at]))];
    }
}
