namespace Stellwerk.Lists;

/// <summary>A way to sort the rows, as offered on the page.</summary>
public sealed record RowOrder(string Name, Func<IEnumerable<Row>, IEnumerable<Row>> Sort)
{
    public static IReadOnlyList<RowOrder> All { get; } =
    [
        new("Sort by name", rows => rows.OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)),
        new("Largest first", rows => rows.OrderByDescending(r => r.Size)),
        new("Newest first", rows => rows.OrderByDescending(r => r.Date)),
    ];

    /// <summary>What the box and a screen reader show.</summary>
    public override string ToString() => Name;
}
