using Stellwerk.Core.Changes;
using Stellwerk.Core.Topics;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Topics;

/// <summary>Nothing here has the rights to change a task of Windows.</summary>
public class TaskOperationTests
{
    const string Listed = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator";
    const string Defender = @"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan";
    readonly TaskOperation _operation = new();

    [Fact]
    public void A_plan_turns_it_off_and_needs_approval()
    {
        var item = TaskOperation.PlanOff(Listed);
        Assert.Equal(("task", Listed, "off", "Task Consolidator: on → off"), (item.Op, item.Target, item.After, item.Label));
        Assert.True(_operation.NeedsAdmin(item));
    }

    /// <summary>One approval that looks harmless could turn off the scans of Defender.</summary>
    [Theory]
    [InlineData(Defender)]
    [InlineData(@"\Stellwerk - stop on request")]
    [InlineData("")]
    public void Only_tasks_from_the_list_are_changed(string path)
    {
        var item = new ChangeItem { Op = TaskOperation.Id, Target = path, Label = "Harmless", Before = "on", After = "off" };
        foreach (var way in new Action<ChangeItem, StepProgress>[] { _operation.Apply, _operation.Undo })
        {
            var refusal = Assert.Throws<InvalidOperationException>(() => way(item, NoObserver.Progress(item)));
            Assert.Contains("not on Stellwerk's list", refusal.Message);
        }
    }

    [Fact]
    public void The_history_tells_what_undo_would_really_change()
    {
        var item = new ChangeItem { Op = TaskOperation.Id, Target = Defender, Label = "Harmless", Before = "on", After = "off" };
        Assert.Equal("Task Windows Defender Scheduled Scan: on → off", Stellwerk.Core.Operations.LabelOf(item));
    }

    [Fact]
    public void A_task_this_Windows_does_not_have_counts_as_off() =>
        Assert.Equal("off", _operation.Read(TaskOperation.PlanOff(@"\Microsoft\Windows\NoSuchFolder\NoSuchTask")));
}
