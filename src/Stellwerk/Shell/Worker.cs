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
            if (IsBusy && !messages.ShowsProgress && LogLine.InShort(line) is { } text) messages.Text = text;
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

    /// <summary>The page on screen shows something that is no longer so, because the message had a button for undo.</summary>
    public event Action? UndoneFromMessage;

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
        await ApplyAsync(set, rows, question.Lines);
        return true;
    }

    /// <param name="shown">How the question showed what will change.</param>
    public Task<bool> ApplyAsync(ChangeSet set, IReadOnlyList<IBatchRow>? rows = null, IReadOnlyList<Entry>? shown = null) =>
        DoAsync(set.Title, async () =>
        {
            var steps = BatchStep.Of([.. set.Items], shown, rows);
            using var stop = new CancellationTokenSource();
            if (_engine.CanStop(set)) OfferToStop(stop);
            await _engine.ApplyAsync(set, Follow(set, steps, "Changing", stop.Token), stop.Token);
            var done = steps.Where(step => set.Items.Contains(step.Item));      // stopping early takes the rest out of the set
            return new BatchReport(set, steps.Count, OutcomeList.Of(done, _engine, Direction.Apply))
                .AfterApply(undo: () => _ = UndoFromMessageAsync(set));
        });

    public Task<bool> UndoAsync(ChangeSet set) => DoAsync("Undo: " + set.Title, async () =>
    {
        var steps = BatchStep.Of([.. set.Items.Where(i => i.IsActive)]);
        await _engine.UndoAsync(set, Follow(set, steps, "Undoing"));
        return new BatchReport(set, steps.Count, OutcomeList.Of(steps, _engine, Direction.Undo)).AfterUndo();
    });

    async Task UndoFromMessageAsync(ChangeSet set)
    {
        await UndoAsync(set);
        UndoneFromMessage?.Invoke();
    }

    void OfferToStop(CancellationTokenSource stop) =>
        _messages.FollowSteps("Noting the present versions, so you can undo this…", "Stop after this one", () =>
        {
            stop.Cancel();
            _messages.Text = "Stops as soon as the present step is finished…";
        });

    /// <summary>What can be stopped is done step by step. Several others are one block for the helper, which needs an approval.</summary>
    IRunObserver Follow(ChangeSet set, IReadOnlyList<BatchStep> steps, string what, CancellationToken stop = default)
    {
        var isBlock = steps.Count > 1 && !_engine.CanStop(set);
        if (isBlock) _messages.FollowSteps("Windows asks for your approval…");
        var display = new BatchDisplay(steps, _messages);
        return isBlock ? new BlockProgress(steps, display, _log, _ui, what) : new BatchProgress(steps, display, _log, _ui, stop);
    }
}
