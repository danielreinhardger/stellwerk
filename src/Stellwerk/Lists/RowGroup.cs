using Stellwerk.Common;

namespace Stellwerk.Lists;

/// <param name="Folds">For entries that need no attention. The group starts closed and shows how many there are.</param>
public sealed record RowGroup(string Name, bool Folds = false)
{
    public string Name { get; } = Name;
    public bool Folds { get; } = Folds;
}

/// <summary>A group as the page shows it, with the rows that match the search.</summary>
/// <param name="isOpen">Only matters for groups that fold.</param>
public sealed partial class GroupView(RowGroup group, IReadOnlyList<Row> rows, bool isOpen) : Observable
{
    bool _isOpen = isOpen;

    public RowGroup Group => group;
    public IReadOnlyList<Row> Rows => rows;
    public bool Folds => group.Folds;
    public string Header => Folds ? $"{group.Name} ({rows.Count})" : group.Name;
    public bool IsEmpty => rows.Count == 0;
    public bool IsOpen { get => _isOpen; set => Set(ref _isOpen, value); }
}
