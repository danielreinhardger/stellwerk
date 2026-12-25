using System.Security.Principal;

namespace Stellwerk.Core.Changes;

/// <summary>
/// Applies and undoes change sets. Reading the present state can take seconds, so nothing here runs on the caller's thread,
/// which draws the window.
/// </summary>
/// <param name="elevator">Null = run every step in this process, whatever rights it has.</param>
public sealed class Engine(Journal journal, IEnumerable<Operation> operations, IElevator? elevator)
{
    readonly StepRunner _steps = new(operations);

    public Journal Journal => journal;

    /// <summary>True when the batch can end between two steps. Steps with administrator rights run as one block.</summary>
    public bool CanStop(ChangeSet set) => set.Items.Count > 1 && !set.Items.Exists(_steps.NeedsAdmin);

    /// <param name="stop">Ends the run after the present step. What was not started leaves the change set.</param>
    public Task ApplyAsync(ChangeSet set, IRunObserver observer, CancellationToken stop = default) => Task.Run(async () =>
    {
        foreach (var batch in set.Items.GroupBy(_steps.OperationOf)) batch.Key.Prepare([.. batch]);
        foreach (var item in set.Items) item.Status = ItemStatus.Pending;
        journal.Save(set);      // the previous state is on disk before the first change
        await RunAsync(set, [.. set.Items], Direction.Apply, observer, stop);
    });

    public Task UndoAsync(ChangeSet set, IRunObserver observer) => Task.Run(async () =>
    {
        if (journal.Read().Blocker(set) is { } newer)
            throw new InvalidOperationException($"\"{newer.Title}\" ({newer.Time:g}) changed the same thing later. Undo that one first.");
        var newestFirst = set.Items.Where(i => i.IsActive).Reverse().ToList();      // so stacked steps unwind cleanly
        await RunAsync(set, newestFirst, Direction.Undo, observer, CancellationToken.None);
    });

    async Task RunAsync(ChangeSet set, IReadOnlyList<ChangeItem> todo, Direction direction, IRunObserver observer, CancellationToken stop)
    {
        var approved = true;
        try
        {
            var protectedItems = elevator is null || IsAdmin ? [] : todo.Where(_steps.NeedsAdmin).ToList();
            if (protectedItems.Count > 0)
            {
                approved = await RunElevatedAsync(elevator!, set, protectedItems, todo, direction, observer);
                if (!approved) return;
                journal.Save(set);
            }
            foreach (var item in todo.Except(protectedItems))
            {
                if (stop.IsCancellationRequested) set.Items.Remove(item);
                else
                {
                    _steps.Run(item, direction, observer);
                    journal.Save(set);
                }
            }
        }
        finally { Conclude(set, direction, approved); }
    }

    /// <summary>False when the user declined. Then nothing of the batch is done.</summary>
    static async Task<bool> RunElevatedAsync(IElevator elevator, ChangeSet set, List<ChangeItem> items, IReadOnlyList<ChangeItem> todo,
        Direction direction, IRunObserver observer)
    {
        foreach (var item in items) observer.OnStep(item, StepRunner.StepName(direction));
        try
        {
            var plan = new ChangeSet { Id = set.Id, Time = set.Time, Area = set.Area, Title = set.Title, Items = items };
            await elevator.RunAsync(plan, direction, observer.Log);
            return true;
        }
        catch (OperationCanceledException)
        {
            foreach (var item in todo)
            {
                item.Message = "Administrator approval was cancelled.";
                if (direction == Direction.Apply) item.Status = ItemStatus.Failed;
            }
            observer.Log("Administrator approval was cancelled. Nothing that needs it was changed.");
            return false;
        }
        finally
        {
            foreach (var item in items) observer.OnStep(item, "");
        }
    }

    void Conclude(ChangeSet set, Direction direction, bool approved)
    {
        if (direction == Direction.Undo && !set.Items.Exists(i => i.IsActive)) set.Undone = DateTime.Now;
        var nothingHappened = direction == Direction.Apply && (!approved || set.Items.Count == 0);
        if (nothingHappened) journal.Forget(set);
        else journal.Save(set);
    }

    public static bool IsAdmin
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
