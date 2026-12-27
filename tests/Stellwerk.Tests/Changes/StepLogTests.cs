using Stellwerk.Core.Changes;

namespace Stellwerk.Tests.Changes;

/// <summary>What one side writes, the other has to understand.</summary>
public class StepLogTests
{
    static readonly ChangeItem Item = new() { Label = "Print: on → off" };

    [Theory]
    [InlineData(Direction.Apply)]
    [InlineData(Direction.Undo)]
    public void The_beginning_of_a_step_is_recognised(Direction direction)
    {
        Assert.Equal(Item.Label, StepLog.BegunIn(StepLog.Begin(Item, direction)));
        Assert.False(StepLog.IsFailure(StepLog.Begin(Item, direction)));
    }

    [Fact]
    public void So_is_its_end()
    {
        Assert.True(StepLog.IsFailure(StepLog.Failed("broken")));
        foreach (var line in new[] { StepLog.Done(null), StepLog.Done("Restart."), StepLog.Failed("broken"), "  Applying: x", "" })
            Assert.Null(StepLog.BegunIn(line));
        Assert.False(StepLog.IsFailure(StepLog.Done("Restart.")));
    }
}
