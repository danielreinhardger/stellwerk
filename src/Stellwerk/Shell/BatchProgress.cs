using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>Follows a batch that Stellwerk does itself, step by step.</summary>
/// <param name="stop">The user has asked to end it, and the message says so.</param>
sealed class BatchProgress(IReadOnlyList<BatchStep> steps, BatchDisplay display, ActivityLog log, IUiThread ui,
    CancellationToken stop = default) : IRunObserver
{
    public void Log(string line) => log.Write(line);
    public void OnStep(ChangeItem item, string what) => ui.Post(() => Show(item, what));

    void Show(ChangeItem item, string what)
    {
        var at = steps.TakeWhile(step => step.Item != item).Count();
        if (what == "") display.Finish(steps[at], at + 1, item.Status != ItemStatus.Failed);
        else display.Begin(steps[at], at + 1, what, keepsText: stop.IsCancellationRequested);
    }
}
