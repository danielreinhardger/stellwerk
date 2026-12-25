using Stellwerk.Core.Changes;

namespace Stellwerk.Tests.Support;

/// <summary>The user says no to the approval.</summary>
sealed class DecliningElevator : IElevator
{
    public Task RunAsync(ChangeSet plan, Direction direction, Action<string> log) => throw new OperationCanceledException();
}

/// <summary>Runs the plan at once and without administrator rights.</summary>
sealed class ApprovingElevator(Operation operation) : IElevator
{
    /// <summary>What it was asked to do, one line per approval.</summary>
    public List<string> Approved { get; } = [];

    public Task RunAsync(ChangeSet plan, Direction direction, Action<string> log)
    {
        Approved.Add($"{direction}: {string.Join(", ", plan.Items.Select(i => i.Target))}");
        var steps = new StepRunner([operation]);
        foreach (var item in plan.Items) steps.Run(item, direction, NoObserver.Instance);
        return Task.CompletedTask;
    }
}
