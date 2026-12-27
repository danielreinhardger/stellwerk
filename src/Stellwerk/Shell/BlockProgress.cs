using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>Follows a batch that the elevated helper does as one block. While it works, only its log tells how far it is.</summary>
sealed class BlockProgress(IReadOnlyList<BatchStep> steps, BatchDisplay display, ActivityLog log, IUiThread ui, string what) : IRunObserver
{
    BatchStep? _present;
    int _begun;

    public void Log(string line)
    {
        log.Write(line);
        ui.Post(() => Follow(line));
    }

    /// <summary>All of them are announced before the helper starts, which says nothing. At the end each one's result is known.</summary>
    public void OnStep(ChangeItem item, string step)
    {
        if (step == "") ui.Post(() => display.Finish(steps.First(s => s.Item == item), steps.Count, item.Status != ItemStatus.Failed));
    }

    void Follow(string line)
    {
        if (StepLog.IsFailure(line)) FinishPresent(worked: false);
        if (StepLog.BegunIn(line) is not { } label) return;
        FinishPresent(worked: true);
        _begun++;
        _present = steps.FirstOrDefault(step => step.Item.Label == label);
        if (_present is not null) display.Begin(_present, _begun, what);
    }

    void FinishPresent(bool worked)
    {
        if (_present is not null) display.Finish(_present, _begun, worked);
        _present = null;
    }
}
