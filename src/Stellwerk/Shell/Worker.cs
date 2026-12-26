using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>
/// Does one thing at a time and tells the user about it. Everything that changes the PC goes through here, except stopping programs
/// on Home.
/// </summary>
public sealed partial class Worker : Observable
{
    readonly Engine _engine;
    readonly IDialog _dialog;
    readonly MessageBar _messages;
    readonly ActivityLog _log;
    readonly IUiThread _ui;
    bool _isBusy;

    public Worker(Engine engine, IDialog dialog, MessageBar messages, ActivityLog log, IUiThread ui)
    {
        (_engine, _dialog, _messages, _log, _ui) = (engine, dialog, messages, log, ui);
        log.Written += line =>
        {
            if (IsBusy && !messages.ShowsProgress && !string.IsNullOrWhiteSpace(line)) messages.Text = line.Trim();
        };
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value)) Raise(nameof(IsIdle));
        }
    }
    public bool IsIdle => !IsBusy;

    /// <summary>Something was done, whether it worked or not.</summary>
    public event Action? Finished;

    /// <summary>Does something that takes a while. The work returns what to tell about it, or null for nothing.</summary>
    /// <returns>False when it did not work or something else is being done.</returns>
    public async Task<bool> DoAsync(string title, Func<Task<Message?>> work)
    {
        if (IsBusy) return false;
        IsBusy = true;
        _messages.Begin(title);
        _log.Write($"[{DateTime.Now:HH:mm:ss}] {title}");
        Message? result;
        try { result = await work(); }
        catch (Exception e)
        {
            _log.Write("FAILED: " + e.Message);
            result = new(title + " did not work", e.Message, Tone.Bad);
        }
        IsBusy = false;
        _messages.End();
        if (result is not null) _messages.Show(result);
        Finished?.Invoke();
        return result?.Tone != Tone.Bad;
    }

    /// <summary>Shows exactly what will change, then applies it.</summary>
    /// <param name="rows">The rows on the page, one per item, which then show how far each one is.</param>
    /// <returns>False when the user said no, or there was nothing to do.</returns>
    public async Task<bool> ReviewAndApplyAsync(ChangeSet set, Question question, IReadOnlyList<IBatchRow>? rows = null)
    {
        if (set.Items.Count == 0 || IsBusy || !await _dialog.AskAsync(question)) return false;
        await ApplyAsync(set, rows);
        return true;
    }

    public Task<bool> ApplyAsync(ChangeSet set, IReadOnlyList<IBatchRow>? rows = null) => DoAsync(set.Title, async () =>
    {
        using var stop = new CancellationTokenSource();
        var planned = set.Items.Count;
        if (_engine.CanStop(set))
        {
            _messages.FollowSteps("Noting the present versions, so you can undo this…", "Stop after this one", () =>
            {
                stop.Cancel();
                _messages.Text = "Stops as soon as the present step is finished…";
            });
        }
        await _engine.ApplyAsync(set, new BatchProgress(set, rows, _messages, _log, _ui, stop.Token), stop.Token);
        return set.Items.Count == planned ? Summary(set, Direction.Apply) : StoppedEarly(set, planned);
    });

    public Task<bool> UndoAsync(ChangeSet set) => DoAsync("Undo: " + set.Title, async () =>
    {
        await _engine.UndoAsync(set, new BatchProgress(set, null, _messages, _log, _ui, CancellationToken.None));
        return Summary(set, Direction.Undo);
    });

    static Message StoppedEarly(ChangeSet set, int planned)
    {
        var failed = set.Items.Count(i => i.Status == ItemStatus.Failed);
        return new($"Stopped after {set.Items.Count} of {planned}",
            (failed > 0 ? $"{failed} did not work. " : "") + "The rest was left as it was.", Tone.Warn);
    }

    static Message Summary(ChangeSet set, Direction direction)
    {
        var isUndo = direction == Direction.Undo;
        var failed = set.Items.FindAll(i => isUndo ? i.IsActive : i.Status != ItemStatus.Done);
        if (failed.Count > 0)
        {
            var share = failed.Count == set.Items.Count ? "not done" : $"{failed.Count} of {set.Items.Count} not done";
            return new($"{set.Title}: {share}", failed[0].Message ?? "", Tone.Bad);
        }
        var notes = string.Join(" ", set.Items.Select(i => i.Message).OfType<string>().Distinct().Take(2));
        if (notes == "" && !isUndo && set.Journaled) notes = "You can undo this under History.";
        return new((isUndo ? "Undone: " : "Done: ") + set.Title, notes);
    }
}
