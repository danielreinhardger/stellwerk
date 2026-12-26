using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Changes;

public class EngineTests : TemporaryFolder
{
    readonly FakeOperation _operation = new() { State = { ["a"] = "1", ["b"] = "1" } };

    Journal Journal => new(In("journal"));
    IReadOnlyList<ChangeSet> Recorded => Journal.Read().Sets;

    Engine Engine(IElevator? elevator = null) => new(Journal, [_operation], elevator);
    static ChangeSet Set(params (string Target, string After)[] items) => Set(DateTime.Now, items);

    static ChangeSet Set(DateTime time, params (string Target, string After)[] items) => new()
    {
        Time = time,
        Title = "Test",
        Items = [.. items.Select(i => FakeOperation.Plan(i.Target, i.After))],
    };

    void AssertState(string a, string b) => Assert.Equal((a, b), (_operation.State["a"], _operation.State["b"]));

    [Fact]
    public async Task Apply_then_undo_restores_in_reverse_order()
    {
        await Engine().ApplyAsync(Set(("a", "2"), ("b", "3")), NoObserver.Instance);
        AssertState("2", "3");

        await Engine().UndoAsync(Assert.Single(Recorded), NoObserver.Instance);
        AssertState("1", "1");
        Assert.Equal(["apply a", "apply b", "undo b", "undo a"], _operation.Calls);
        Assert.NotNull(Assert.Single(Recorded).Undone);
    }

    [Fact]
    public async Task Before_values_are_on_disk_before_the_first_change()
    {
        string? onDisk = null;
        _operation.OnStep = _ => onDisk ??= Recorded.Single().Items[0].Before;
        await Engine().ApplyAsync(Set(("a", "2")), NoObserver.Instance);
        Assert.Equal("1", onDisk);
    }

    [Fact]
    public async Task A_failed_step_does_not_stop_the_rest_and_the_rest_can_be_undone()
    {
        _operation.Broken.Add("a");
        var set = Set(("a", "2"), ("b", "2"));
        await Engine().ApplyAsync(set, NoObserver.Instance);
        Assert.Equal([ItemStatus.Failed, ItemStatus.Done], set.Items.Select(i => i.Status));
        Assert.Equal("broken", set.Items[0].Message);
        Assert.True(set.CanUndo);

        await Engine().UndoAsync(set, NoObserver.Instance);
        Assert.Equal("1", _operation.State["b"]);
        Assert.NotNull(set.Undone);
    }

    [Fact]
    public async Task A_run_that_was_interrupted_can_still_be_undone()
    {
        var set = Set(("a", "2"), ("b", "2"));
        foreach (var item in set.Items) item.Before = "1";
        _operation.State["a"] = "2";        // crashed after the first step, both are still Pending
        Journal.Save(set);

        await Engine().UndoAsync(Recorded[0], NoObserver.Instance);
        AssertState("1", "1");
        Assert.Equal(["undo a"], _operation.Calls);
    }

    [Fact]
    public async Task Newer_change_to_the_same_target_has_to_be_undone_first()
    {
        var first = Set(DateTime.Now.AddMinutes(-1), ("a", "2"));
        var second = Set(DateTime.Now, ("a", "3"));
        await Engine().ApplyAsync(first, NoObserver.Instance);
        await Engine().ApplyAsync(second, NoObserver.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Engine().UndoAsync(first, NoObserver.Instance));
        Assert.Equal("3", _operation.State["a"]);

        await Engine().UndoAsync(second, NoObserver.Instance);
        await Engine().UndoAsync(first, NoObserver.Instance);
        Assert.Equal("1", _operation.State["a"]);
    }

    [Fact]
    public async Task Cancelled_approval_changes_nothing()
    {
        if (Account.IsAdmin) return;        // then nobody is asked
        _operation.Protected.Add("a");
        var set = Set(("a", "2"), ("b", "2"));
        await Engine(new DecliningElevator()).ApplyAsync(set, NoObserver.Instance);
        AssertState("1", "1");
        Assert.All(set.Items, i => Assert.Equal(ItemStatus.Failed, i.Status));
        Assert.False(set.CanUndo);
        Assert.Empty(Recorded);
    }

    [Fact]
    public async Task One_approval_covers_the_steps_that_need_it_and_the_rest_runs_here()
    {
        if (Account.IsAdmin) return;
        _operation.State["c"] = "1";
        _operation.Protected.UnionWith(["b", "c"]);
        var elevator = new ApprovingElevator(_operation);
        await Engine(elevator).ApplyAsync(Set(("a", "2"), ("b", "2"), ("c", "2")), NoObserver.Instance);
        await Engine(elevator).UndoAsync(Assert.Single(Recorded), NoObserver.Instance);
        Assert.Equal(["Apply: b, c", "Undo: c, b"], elevator.Approved);
        Assert.Equal(["apply b", "apply c", "apply a", "undo c", "undo b", "undo a"], _operation.Calls);
        Assert.NotNull(Assert.Single(Recorded).Undone);
    }

    [Fact]
    public async Task Reading_the_present_state_never_holds_up_the_window()
    {
        using var answer = new ManualResetEventSlim();
        _operation.OnRead = () => Assert.True(answer.Wait(5000));       // as slow as asking winget about many programs
        var run = Engine().ApplyAsync(Set(("a", "2")), NoObserver.Instance);
        Assert.False(run.IsCompleted);      // the caller has control again while the first question is still open
        answer.Set();
        await run;
        Assert.Equal("2", _operation.State["a"]);
    }

    [Fact]
    public async Task Stopping_early_finishes_the_step_and_forgets_the_rest()
    {
        using var stop = new CancellationTokenSource();
        _operation.OnStep = _ => stop.Cancel();
        await Engine().ApplyAsync(Set(("a", "2"), ("b", "2")), NoObserver.Instance, stop.Token);
        AssertState("2", "1");
        Assert.Equal(["a"], Assert.Single(Recorded).Items.Select(i => i.Target));
    }

    [Fact]
    public void Only_batches_that_run_step_by_step_can_be_stopped()
    {
        Assert.True(Engine().CanStop(Set(("a", "2"), ("b", "2"))));
        Assert.False(Engine().CanStop(Set(("a", "2"))));
        _operation.Protected.Add("b");
        Assert.False(Engine().CanStop(Set(("a", "3"), ("b", "3"))));        // one approval, one block
    }

    [Fact]
    public async Task Every_item_reports_when_it_starts_and_ends()
    {
        _operation.Broken.Add("b");
        var observer = new StepRecorder();
        await Engine().ApplyAsync(Set(("a", "2"), ("b", "2")), observer);
        Assert.Equal(["a:Changing", "a:Done", "b:Changing", "b:Failed"], observer.Steps);
    }

    [Fact]
    public async Task An_operation_nobody_knows_is_refused_before_anything_is_changed()
    {
        var set = Set(("a", "2"));
        set.Items.Add(new() { Op = "unheard-of", Target = "x" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Engine().ApplyAsync(set, NoObserver.Instance));
        Assert.Empty(_operation.Calls);
        Assert.Empty(Recorded);
    }
}
