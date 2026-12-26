using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;

namespace Stellwerk.History;

/// <summary>Everything that was changed, day by day, with a way back.</summary>
public sealed partial class HistoryModel : Observable, IPage
{
    readonly Journal _journal;
    readonly Worker _worker;
    IReadOnlyList<HistoryDay> _days = [];
    bool _isEmpty;
    string _problem = "";

    public HistoryModel(Journal journal, Worker worker)
    {
        (_journal, _worker) = (journal, worker);
        worker.Finished += async () =>
        {
            if (IsVisible) await LoadAsync();
        };
    }

    /// <summary>Set by the page. Nobody needs a new list while another page is shown, because every visit loads it.</summary>
    public bool IsVisible { get; set; }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<HistoryDay> Days { get => _days; private set => Set(ref _days, value); }
    /// <summary>True once it is known that there is nothing to show.</summary>
    public bool IsEmpty { get => _isEmpty; private set => Set(ref _isEmpty, value); }
    /// <summary>Which records cannot be read, or "".</summary>
    public string Problem { get => _problem; private set => Set(ref _problem, value); }

    public async Task LoadAsync()
    {
        var history = await Task.Run(_journal.Read);
        Days = [.. history.Sets
            .GroupBy(changes => changes.Time.Date)
            .Select(day => new HistoryDay(NameOf(day.Key), [.. day.Select(changes => new HistoryEntry(changes, history))]))];
        IsEmpty = history.Sets.Count == 0;
        Problem = history.Unreadable.Count == 0 ? "" : $"Unreadable records: {string.Join(", ", history.Unreadable)}";
    }

    public async Task UndoAsync(HistoryEntry entry)
    {
        await _worker.UndoAsync(entry.Changes);
        await LoadAsync();
    }

    static string NameOf(DateTime day) => (DateTime.Today - day).Days switch
    {
        0 => "Today",
        1 => "Yesterday",
        _ => day.ToString("D"),
    };
}
