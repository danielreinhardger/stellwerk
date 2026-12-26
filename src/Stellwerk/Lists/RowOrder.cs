namespace Stellwerk.Lists;

/// <summary>A way to sort the rows, as offered on the page.</summary>
public sealed class RowOrder(string name, Func<IEnumerable<Row>, IEnumerable<Row>> sort)
{
    public string Name => name;
    public IEnumerable<Row> Sort(IEnumerable<Row> rows) => sort(rows);

    public static IReadOnlyList<RowOrder> All { get; } =
    [
        new("Sort by name", rows => rows.OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)),
        new("Largest first", rows => rows.OrderByDescending(r => r.Size)),
        new("Newest first", rows => rows.OrderByDescending(r => r.Date)),
    ];
}
