using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Changes;

/// <summary>The helper's side of the hand-over, without administrator rights.</summary>
public class ElevatedHelperTests : TemporaryFolder
{
    const int Finished = 0, PlanWasChanged = 3;

    readonly FakeOperation _operation = new() { State = { ["a"] = "1", ["b"] = "1" }, Broken = { "b" }, Protected = { "a", "b" } };

    string WritePlan(params ChangeItem[] items) => Write("plan.json", Json.Write(new ChangeSet { Items = [.. items] }));

    static ChangeItem Item(string target)
    {
        var item = FakeOperation.Plan(target, "2");
        item.Before = "1";
        return item;
    }

    int Run(Direction direction, string plan, string? checksum = null) =>
        ElevatedHelper.Run(direction, plan, checksum ?? Checksum.OfFile(plan), [_operation], In("answers"));

    ChangeSet Result => Json.Read<ChangeSet>(File.ReadAllText(In("answers", "plan.json.result")));

    [Fact]
    public void Helper_runs_the_plan_and_reports_back()
    {
        var plan = WritePlan(Item("a"), Item("b"));
        Assert.Equal(Finished, Run(Direction.Apply, plan));
        Assert.Equal(("2", "1"), (_operation.State["a"], _operation.State["b"]));

        Assert.Equal([ItemStatus.Done, ItemStatus.Failed], Result.Items.Select(i => i.Status));
        Assert.Contains("Applying: a", File.ReadAllText(In("answers", "plan.json.log")));
        Assert.Equal([plan], Directory.GetFiles(Folder));       // nothing is written next to the plan, where others could redirect it
    }

    [Fact]
    public void Helper_undoes_too()
    {
        _operation.State["a"] = "2";
        var plan = WritePlan(Item("a"));
        Assert.Equal(Finished, Run(Direction.Undo, plan));
        Assert.Equal("1", _operation.State["a"]);
        Assert.Equal(ItemStatus.Undone, Result.Items[0].Status);
    }

    [Fact]
    public void Helper_refuses_what_needs_no_administrator_rights()
    {
        var plan = WritePlan(Item("smuggled"), Item("a"));
        Assert.Equal(Finished, Run(Direction.Apply, plan));
        Assert.Equal(["apply a"], _operation.Calls);
        Assert.Equal((ItemStatus.Failed, "This needs no administrator rights, so it was refused."),
            (Result.Items[0].Status, Result.Items[0].Message));
    }

    [Fact]
    public void Old_answers_are_forgotten()
    {
        var (old, recent) = (Write(@"answers\old.log", ""), Write(@"answers\recent.log", ""));
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));
        Run(Direction.Apply, WritePlan(Item("a")));
        Assert.Equal((false, true), (File.Exists(old), File.Exists(recent)));
    }

    [Fact]
    public void Helper_refuses_a_plan_that_was_changed_after_the_approval()
    {
        var plan = WritePlan(Item("a"));
        var approved = Checksum.OfFile(plan);
        File.AppendAllText(plan, " ");
        Assert.Equal(PlanWasChanged, Run(Direction.Apply, plan, approved));
        Assert.Equal("1", _operation.State["a"]);
        Assert.False(Directory.Exists(In("answers")));
    }

    [Fact]
    public void Command_line_carries_the_checksum_of_the_plan()
    {
        var plan = WritePlan(Item("a"));
        Assert.Equal([ElevatedHelper.Switch, "Undo", plan, "abc"], ElevatedHelper.Arguments(Direction.Undo, plan, "abc"));
    }

    [Fact]
    public void The_window_follows_the_log_line_by_line()
    {
        var file = In("run.log");
        var tail = new LogTail(file);
        var shown = new List<string>();
        tail.Pump(shown.Add);       // the helper has not started yet
        Assert.Empty(shown);

        using var log = new LogFile(file);
        log.Log("Applying: ü → a");
        tail.Pump(shown.Add);
        log.Log("  done");
        tail.Pump(shown.Add);
        tail.Pump(shown.Add);
        Assert.Equal(["Applying: ü → a", "  done"], shown);
    }

    [Fact]
    public void A_line_that_is_still_being_written_is_shown_when_it_is_complete()
    {
        var file = Write("run.log", "one\r\ntw");
        var tail = new LogTail(file);
        var shown = new List<string>();
        tail.Pump(shown.Add);
        Assert.Equal(["one"], shown);
        File.AppendAllText(file, "o\r\n");
        tail.Pump(shown.Add);
        Assert.Equal(["one", "two"], shown);
    }
}
