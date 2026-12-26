namespace Stellwerk.Core.Changes;

/// <summary>Runs single steps in this process. Used by the engine and, with administrator rights, by the helper.</summary>
public sealed class StepRunner(IEnumerable<Operation> operations)
{
    readonly Dictionary<string, Operation> _operations = operations.ToDictionary(o => o.Name);

    public Operation OperationOf(ChangeItem item) =>
        _operations.GetValueOrDefault(item.Op) ?? throw new InvalidOperationException($"Unknown operation \"{item.Op}\"");

    public bool NeedsAdmin(ChangeItem item) => OperationOf(item).NeedsAdmin(item);

    public static string StepName(Direction direction) => direction == Direction.Undo ? "Undoing" : "Changing";

    /// <summary>A failure is noted on the item and never stops the batch.</summary>
    public void Run(ChangeItem item, Direction direction, IRunObserver observer)
    {
        observer.Log($"{(direction == Direction.Undo ? "Undoing" : "Applying")}: {item.Label}");
        observer.OnStep(item, StepName(direction));
        item.Message = null;
        try
        {
            var progress = new StepProgress(item, observer);
            if (direction == Direction.Undo) Undo(item, progress);
            else Apply(item, progress);
            observer.Log(item.Message is null ? "  done" : "  done, note: " + item.Message);
        }
        catch (Exception e)
        {
            item.Message = e.Message;
            // A failed undo can be tried again. A change that failed halfway has to stay undoable.
            if (direction == Direction.Apply) item.Status = IsHalfDone(item) ? ItemStatus.Pending : ItemStatus.Failed;
            observer.Log("  FAILED: " + e.Message);
        }
        observer.OnStep(item, "");
    }

    bool IsHalfDone(ChangeItem item)
    {
        if (item.Before is null || !_operations.TryGetValue(item.Op, out var operation)) return false;
        try { return operation.Read(item) != item.Before; }
        catch (Exception) { return false; }     // then nothing could be changed either
    }

    void Apply(ChangeItem item, StepProgress progress)
    {
        OperationOf(item).Apply(item, progress);
        item.Status = ItemStatus.Done;
    }

    void Undo(ChangeItem item, StepProgress progress)
    {
        var operation = OperationOf(item);
        var now = operation.Read(item);
        if (now is null || now != item.Before) operation.Undo(item, progress);
        item.Status = ItemStatus.Undone;
    }
}
