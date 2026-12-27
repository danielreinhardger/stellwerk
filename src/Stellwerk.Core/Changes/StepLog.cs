namespace Stellwerk.Core.Changes;

/// <summary>
/// The lines that a run writes about its steps. The helper sends the window nothing but these while it works, so the same class writes
/// and reads them.
/// </summary>
public static class StepLog
{
    const string Applying = "Applying: ", Undoing = "Undoing: ", Failure = "  FAILED: ";

    internal static string Begin(ChangeItem item, Direction direction) => (direction == Direction.Undo ? Undoing : Applying) + item.Label;
    internal static string Done(string? note) => note is null ? "  done" : "  done, note: " + note;
    internal static string Failed(string reason) => Failure + reason;

    /// <summary>The label of the item that begins with this line, or null.</summary>
    public static string? BegunIn(string line) => new[] { Applying, Undoing }
        .Where(start => line.StartsWith(start, StringComparison.Ordinal))
        .Select(start => line[start.Length..])
        .FirstOrDefault();

    public static bool IsFailure(string line) => line.StartsWith(Failure, StringComparison.Ordinal);
}
