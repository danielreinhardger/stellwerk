using Stellwerk.Core.Changes;

namespace Stellwerk.Tests.Changes;

public class ChangeHistoryTests
{
    static readonly DateTime Start = new(2026, 12, 25, 8, 0, 0);

    static ChangeItem Item(string target, ItemStatus status, string operation = "service") =>
        new() { Op = operation, Target = target, Status = status, Before = "old" };

    static ChangeSet Set(int minute, params ChangeItem[] items) =>
        new() { Id = $"set-{minute}", Time = Start.AddMinutes(minute), Items = [.. items] };

    /// <summary>A set that was undone as a whole.</summary>
    static ChangeSet Undone(int minute, params ChangeItem[] items)
    {
        var set = Set(minute, items);
        set.Undone = set.Time.AddMinutes(1);
        return set;
    }

    /// <summary>As the journal returns it: newest first.</summary>
    static ChangeHistory History(params ChangeSet[] sets) => new([.. sets.OrderByDescending(s => s.Time)], []);

    [Theory]
    [InlineData(ItemStatus.Done, true)]
    [InlineData(ItemStatus.Pending, true)]      // interrupted, so it may have changed something
    [InlineData(ItemStatus.Failed, false)]
    [InlineData(ItemStatus.Undone, false)]
    public void A_later_change_blocks_while_it_is_in_force(ItemStatus later, bool blocks)
    {
        var mine = Set(1, Item("StiSvc", ItemStatus.Done));
        var other = Set(2, Item("stisvc", later));
        Assert.Equal(blocks ? other : null, History(mine, other).Blocker(mine));
    }

    [Theory]
    [InlineData(ItemStatus.Done, true)]
    [InlineData(ItemStatus.Pending, true)]
    [InlineData(ItemStatus.Failed, false)]
    [InlineData(ItemStatus.Undone, false)]
    public void What_needs_no_undo_cannot_be_blocked(ItemStatus status, bool isBlocked)
    {
        var mine = Set(1, Item("StiSvc", status), Item("RasMan", ItemStatus.Done));
        var other = Set(2, Item("StiSvc", ItemStatus.Done));
        Assert.Equal(isBlocked, History(mine, other).Blocker(mine) is not null);
    }

    /// <summary>Such as noid-privacy, whose modules touch the same settings here and there.</summary>
    [Fact]
    public void What_cannot_be_read_back_is_undone_in_order_whatever_it_is_called()
    {
        static ChangeItem Unknown(string target, string operation = "noid") =>
            new() { Op = operation, Target = target, Status = ItemStatus.Done };
        var mine = Set(1, Unknown("Privacy"));
        var other = Set(2, Unknown("Privacy,AntiAI"));
        Assert.Same(other, History(mine, other).Blocker(mine));
        Assert.Null(History(mine, Set(2, Unknown("Privacy", operation: "service"))).Blocker(mine));
    }

    [Fact]
    public void Earlier_unrelated_and_undone_changes_do_not_block()
    {
        var mine = Set(5, Item("StiSvc", ItemStatus.Done));
        var history = History(
            mine,
            Set(1, Item("StiSvc", ItemStatus.Done)),
            Set(6, Item("RasMan", ItemStatus.Done)),
            Set(7, Item("StiSvc", ItemStatus.Done, operation: "winget")),
            Undone(8, Item("StiSvc", ItemStatus.Done)));
        Assert.Null(history.Blocker(mine));
    }

    [Fact]
    public void The_newest_of_several_blockers_is_named()
    {
        var mine = Set(1, Item("StiSvc", ItemStatus.Done));
        var newest = Set(3, Item("RasMan", ItemStatus.Done), Item("StiSvc", ItemStatus.Done));
        Assert.Same(newest, History(mine, Set(2, Item("StiSvc", ItemStatus.Done)), newest).Blocker(mine));
    }

    [Fact]
    public void In_force_is_the_newest_change_that_worked_and_was_not_undone()
    {
        var expected = Item("StiSvc", ItemStatus.Done);
        var inForce = History(
            Set(1, Item("StiSvc", ItemStatus.Done), Item("Gone", ItemStatus.Undone), Item("Other", ItemStatus.Done, operation: "setting")),
            Set(2, expected),
            Undone(3, Item("StiSvc", ItemStatus.Undone)),
            Set(4, Item("StiSvc", ItemStatus.Failed)),
            Set(5, Item("StiSvc", ItemStatus.Pending))).InForce("service");
        Assert.Same(expected, Assert.Single(inForce).Value);
        Assert.Same(expected, inForce["STISVC"]);
    }

    [Theory]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    [InlineData(ItemStatus.Undone)]
    public void Last_change_is_the_newest_even_if_it_failed_or_was_undone(ItemStatus status)
    {
        var item = Item("StiSvc", status);
        var newest = Set(2, Item("RasMan", ItemStatus.Done), item);
        var last = History(Set(1, Item("StiSvc", ItemStatus.Done)), newest).LastChange("service", "stisvc");
        Assert.Same(newest, last?.Set);
        Assert.Same(item, last?.Item);
    }

    [Fact]
    public void Last_change_leaves_out_what_never_finished_and_other_kinds()
    {
        var finished = Set(1, Item("StiSvc", ItemStatus.Done));
        var history = History(
            finished,
            Set(2, Item("StiSvc", ItemStatus.Pending)),
            Set(3, Item("StiSvc", ItemStatus.Done, operation: "winget")));
        Assert.Same(finished, history.LastChange("service", "StiSvc")?.Set);
        Assert.Null(history.LastChange("service", "RasMan"));
    }

    [Fact]
    public void Undo_is_offered_while_a_step_is_in_force()
    {
        Assert.True(Set(1, Item("a", ItemStatus.Failed), Item("b", ItemStatus.Pending)).CanUndo);
        Assert.False(Set(1, Item("a", ItemStatus.Failed), Item("b", ItemStatus.Undone)).CanUndo);
        Assert.False(Undone(1, Item("a", ItemStatus.Done)).CanUndo);
    }
}
