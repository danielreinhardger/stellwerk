using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>An entry on a page that shows how far Stellwerk is with it.</summary>
public interface IBatchRow
{
    string Title { get; }
    void Show(Phase phase, string state);
}

/// <summary>Shows how far a batch is, on the rows of the page and in the message.</summary>
sealed class BatchProgress : IRunObserver
{
    readonly IReadOnlyList<ChangeItem> _items;
    readonly IReadOnlyList<IBatchRow>? _rows;
    readonly MessageBar _messages;
    readonly ActivityLog _log;
    readonly IUiThread _ui;
    readonly CancellationToken _stop;

    /// <param name="rows">One per item, or null when no page shows them.</param>
    public BatchProgress(ChangeSet set, IReadOnlyList<IBatchRow>? rows, MessageBar messages, ActivityLog log, IUiThread ui,
        CancellationToken stop)
    {
        _items = [.. set.Items];        // stopping early takes the rest out of the set
        (_rows, _messages, _log, _ui, _stop) = (rows, messages, log, ui, stop);
        foreach (var row in rows ?? []) row.Show(Phase.Waiting, "Waiting");
    }

    public void Log(string line) => _log.Write(line);

    public void OnStep(ChangeItem item, string step) => _ui.Post(() => Show(item, step));

    void Show(ChangeItem item, string step)
    {
        var (at, isFinished) = (_items.TakeWhile(i => i != item).Count(), step == "");
        var row = _rows?[at];
        if (!isFinished) row?.Show(Phase.Working, step);
        else if (item.Status == ItemStatus.Failed) row?.Show(Phase.Failed, "Failed");
        else row?.Show(Phase.Done, "Done");

        if (!_messages.ShowsProgress) return;
        _messages.Progress = (at + (isFinished ? 1.0 : 0)) / _items.Count;
        if (isFinished || _stop.IsCancellationRequested) return;
        _messages.Text = $"{at + 1} of {_items.Count}: {row?.Title ?? item.Label}, {step.ToLowerInvariant()}…";
    }
}
