using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>Where a batch shows how far it is: on the rows of the page and in the message.</summary>
sealed class BatchDisplay
{
    readonly int _count;
    readonly MessageBar _messages;

    public BatchDisplay(IReadOnlyList<BatchStep> steps, MessageBar messages)
    {
        (_count, _messages) = (steps.Count, messages);
        foreach (var step in steps) step.Row?.Show(Phase.Waiting, "Waiting");
    }

    /// <param name="number">The how manieth it is, from 1.</param>
    /// <param name="what">What happens to it, such as "Changing".</param>
    /// <param name="keepsText">The message says something else that matters more.</param>
    public void Begin(BatchStep step, int number, string what, bool keepsText = false)
    {
        step.Row?.Show(Phase.Working, what);
        ShowShare(number - 1);
        if (_messages.ShowsProgress && !keepsText) _messages.Text = $"{number} of {_count}: {step.Name}, {what.ToLowerInvariant()}…";
    }

    public void Finish(BatchStep step, int number, bool worked)
    {
        step.Row?.Show(worked ? Phase.Done : Phase.Failed, worked ? "Done" : "Failed");
        ShowShare(number);
    }

    /// <summary>A single change has no share worth showing.</summary>
    void ShowShare(int finished)
    {
        if (_messages.ShowsProgress) _messages.Progress = (double)finished / _count;
    }
}
