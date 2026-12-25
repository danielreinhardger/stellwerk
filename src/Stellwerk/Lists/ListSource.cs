using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Lists;

/// <summary>Where a list puts what it finds, as it arrives. Slow parts do not hold up quick ones.</summary>
public interface IListSink
{
    /// <param name="part">Rows that are read together. They replace the ones the same part had before.</param>
    void ShowRows(string part, IReadOnlyList<Row> rows);
    /// <param name="notice">Null removes it.</param>
    void ShowNotice(Notice? notice);
    void ShowWaiting(string forWhat);
}

/// <summary>What one list page is about: its texts, its rows and how to change them.</summary>
public abstract class ListSource
{
    public abstract string Title { get; }
    public abstract string Intro { get; }
    public abstract string SearchHint { get; }
    /// <summary>What happens to the selected rows, as the text of a button.</summary>
    public abstract string Verb { get; }
    /// <summary>What to know before agreeing.</summary>
    public abstract string DialogText { get; }
    public abstract string EmptyText { get; }
    /// <summary>In the order in which they are shown.</summary>
    public abstract IReadOnlyList<RowGroup> Groups { get; }
    /// <summary>Whether the user can choose the order. Otherwise rows stay as they were read.</summary>
    public virtual bool Sorts => false;

    /// <summary>What to say on a PC of a company or school, where nothing is recommended.</summary>
    protected static Notice Managed => new("An organisation manages this PC",
        "So nothing is recommended here. A change can break its rules, and it may set things back.", Tone.Warn, "Show in Settings",
        "ms-settings:workplace");

    /// <summary>Called on the window's thread.</summary>
    public abstract Task LoadAsync(IListSink sink);

    /// <summary>The change set for these rows, with one item per row in the same order.</summary>
    public ChangeSet Plan(IReadOnlyList<Row> rows) => new()
    {
        Area = Title,
        Title = TitleOf(rows),
        Items = [.. rows.Select(r => r.Change!())],
    };

    /// <summary>What changing these rows is called in the dialog and in the history.</summary>
    protected abstract string TitleOf(IReadOnlyList<Row> rows);
}
