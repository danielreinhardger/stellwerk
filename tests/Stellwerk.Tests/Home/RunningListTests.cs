using Stellwerk.Common;
using Stellwerk.Core.Running;
using Stellwerk.Home;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Home;

public class RunningListTests
{
    readonly FakeStopper _stopper = new();
    readonly MessageBar _messages = new();
    readonly ActivityLog _log = new(new SameThread());

    RunningList List(params RunningItem[] items) => List(new FakeDialog(), items);

    RunningList List(IDialog dialog, params RunningItem[] items)
    {
        var list = new RunningList(_stopper.StopAsync, _ => [], _messages, _log, dialog);
        list.Show(items);
        return list;
    }

    Message Told => new(_messages.Title, _messages.Text, _messages.Tone, _messages.ActionText);

    [Fact]
    public void Before_the_first_look_it_says_that_it_looks()
    {
        var list = new RunningList(_stopper.StopAsync, _ => [], _messages, _log, new FakeDialog());
        Assert.Equal(("Looking at what is running…", "This takes a moment.", ""), (list.Headline, list.Summary, list.Glyph));
    }

    [Fact]
    public void Every_state_has_its_list()
    {
        var list = List(Sample.Service("idle"), Sample.Service("used", RunState.InUse), Sample.Service("fixed", RunState.Fixed),
            Sample.Program("other"));
        Assert.Equal(["idle"], list.Idle.Select(r => r.Title));
        Assert.Equal(["used", "fixed"], list.InUse.Select(r => r.Title));
        Assert.Equal(["other"], list.Others.Select(r => r.Title));
        Assert.Equal(("In use or left alone (2)", "Other background programs (1)"), (list.InUseTitle, list.OthersTitle));
    }

    [Fact]
    public void Nothing_idle_means_nothing_to_stop()
    {
        var list = List(Sample.Service("used", RunState.InUse));
        Assert.Equal(("Nothing to stop", "Everything Stellwerk knows is either stopped or in use."), (list.Headline, list.Summary));
        Assert.Equal((Glyphs.Check, "", ""), (list.Glyph, list.StopAllText, list.OthersTitle));
    }

    [Fact]
    public void One_idle_thing_needs_no_button_for_all()
    {
        var list = List(Sample.Service("a"));
        Assert.Equal(("1 thing is running that nobody uses", "", Glyphs.Stop), (list.Headline, list.StopAllText, list.Glyph));
        Assert.Equal($"You can stop it now and free {Format.Bytes(20 * Sample.Megabyte)}. It comes back.",
            list.Summary);
    }

    /// <summary>Its process goes on, so nothing gets free.</summary>
    [Fact]
    public async Task Stopping_a_service_that_shares_its_process_promises_no_memory()
    {
        var shared = Sample.Service("a") with { SharedWith = 3 };
        var list = List(shared);
        Assert.Equal("You can stop it now. It comes back.", list.Summary);
        Assert.Equal($"You can stop them now and free {Format.Bytes(20 * Sample.Megabyte)}. Each one says when it comes back.",
            List(shared, Sample.Service("b")).Summary);

        await list.StopAllAsync();
        Assert.Equal(new("Stopped a", "That frees hardly any memory, because other services run in the same process."), Told);
    }

    [Fact]
    public void Several_idle_things_can_be_stopped_together()
    {
        var list = List(Sample.Service("a"), Sample.Service("b"));
        Assert.Equal(("2 things are running that nobody uses", "Stop all 2", true), (list.Headline, list.StopAllText, list.CanStopAll));
        Assert.Equal($"You can stop them now and free {Format.Bytes(40 * Sample.Megabyte)}. Each one says when it comes back.",
            list.Summary);
    }

    [Fact]
    public void Rows_stay_the_same_and_only_change_what_they_say()
    {
        var list = List(Sample.Service("a"), Sample.Service("b"));
        var first = list.Idle[0];
        list.Show([Sample.Service("c"), Sample.Service("a", memory: 90 * Sample.Megabyte)]);
        Assert.Same(first, list.Idle[0]);
        Assert.Equal(Format.Bytes(90 * Sample.Megabyte), first.Memory);
        Assert.Equal(["a", "c"], list.Idle.Select(r => r.Title));
    }

    [Fact]
    public void A_problem_with_looking_keeps_the_rows()
    {
        var list = List(Sample.Service("a"));
        list.ShowProblem("Access denied");
        Assert.Equal(("Could not read what is running", "Access denied"), (list.Headline, list.Summary));
        Assert.Single(list.Idle);
    }

    [Fact]
    public async Task Stopping_all_leaves_other_programs_alone()
    {
        var list = List(Sample.Service("a"), Sample.Service("b"), Sample.Program("other"));
        await list.StopAllAsync();
        Assert.Equal(["a", "b"], _stopper.Asked);
        Assert.Empty(list.Idle);
        Assert.Equal("Nothing to stop", list.Headline);
        Assert.Equal(new Message("Stopped 2", $"{Format.Bytes(40 * Sample.Megabyte)} free again."), Told);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stopping_all_asks_when_something_does_not_come_back_by_itself(bool answer)
    {
        var dialog = new FakeDialog(answer);
        var list = List(dialog, Sample.Service("a"), Sample.Program("steam", RunState.Idle, Sample.Rule("steam", isApp: true)) with
        {
            Back = "Comes back when you open it.",
        });
        await list.StopAllAsync();
        var question = Assert.Single(dialog.Asked);
        Assert.Equal(("Stop all 2?", "Stop all"), (question.Title, question.Button));
        Assert.Equal([("steam", "Comes back when you open it.")], question.Lines.Select(l => (l.Title, l.Detail)));
        Assert.Equal(answer ? 2 : 0, _stopper.Asked.Count);
    }

    [Fact]
    public async Task While_it_stops_a_row_waits_and_a_new_look_leaves_it_alone()
    {
        var list = List(Sample.Service("a"), Sample.Service("b"));
        var row = list.Idle[0];
        _stopper.OnStop = () =>
        {
            Assert.True(row.IsStopping);
            Assert.False(list.CanStopAll);
            list.Show([Sample.Service("b")]);
            Assert.Contains(row, list.Idle);
            Assert.False(list.CanStopAll);
        };
        await list.StopAsync(row);
        Assert.False(row.IsStopping);
        Assert.Equal(["b"], list.Idle.Select(r => r.Title));
        Assert.True(list.CanStopAll);
    }

    /// <summary>Several take seconds, and until the last one is done, nobody would see that anything happens.</summary>
    [Fact]
    public async Task Each_thing_goes_as_soon_as_it_is_stopped()
    {
        _stopper.Problems["b"] = "Something uses it right now.";
        var list = List(Sample.Service("a"), Sample.Service("b"), Sample.Service("c"));
        List<string> seen = [];
        _stopper.OnStop = () => seen.Add($"{list.Headline}, {list.StopAllText}");
        _stopper.AfterEach = _ => seen.Add(
            $"{list.Headline}, {list.StopAllText} " + string.Join(" ", list.Idle.Select(r => r.Title + (r.IsStopping ? "…" : r.Note))));
        await list.StopAllAsync();
        Assert.Equal(
        [
            "3 things are running that nobody uses, Stopping…",
            "2 things are running that nobody uses, Stopping… b… c…",
            "2 things are running that nobody uses, Stopping… bSomething uses it right now. c…",
            "1 thing is running that nobody uses, Stopping… bSomething uses it right now.",
        ], seen);
        Assert.Equal(("", true), (list.StopAllText, list.CanStopAll));
    }

    [Fact]
    public async Task The_log_says_what_became_of_each()
    {
        _stopper.Problems["b"] = "Something uses it right now.";
        var list = List(Sample.Service("a"), Sample.Service("b"), Sample.Service("c") with { SharedWith = 3 });
        await list.StopAllAsync();
        await list.StopAsync(list.Idle[0]);
        var lines = _log.Lines.Select(l => l.Text).ToList();
        Assert.Matches(@"^\[\d\d:\d\d:\d\d\] Stop 3$", lines[0]);
        var free = Format.Bytes(20 * Sample.Megabyte);
        Assert.Equal([$"  a: stopped, {free} free again", "  b: Something uses it right now.", "  c: stopped"], lines[1..4]);
        Assert.Matches(@"^\[\d\d:\d\d:\d\d\] Stop b$", lines[4]);
        Assert.Equal(["  b: Something uses it right now."], lines[5..]);
    }

    [Fact]
    public async Task The_message_lists_what_became_of_each_with_problems_first_and_then_the_largest()
    {
        _stopper.Problems["b"] = "Something uses it right now.";
        await List(Sample.Service("a"), Sample.Service("b"), Sample.Service("c") with { SharedWith = 3 },
            Sample.Service("d", memory: 90 * Sample.Megabyte)).StopAllAsync();
        Assert.Equal(
        [
            ("b", "", 0, "Something uses it right now."), ("d", Format.Bytes(90 * Sample.Megabyte), 1, ""),
            ("a", Format.Bytes(20 * Sample.Megabyte), 0.22, ""), ("c", "stopped", 0, ""),
        ], _messages.Results.Select(r => (r.Name, r.Amount, Math.Round(r.Share, 2), r.Problem)));
    }

    [Fact]
    public async Task What_could_not_be_stopped_stays_with_the_reason()
    {
        _stopper.Problems["a"] = "In use by Paint.";
        var list = List(Sample.Service("a"));
        await list.StopAsync(list.Idle[0]);
        Assert.Equal("In use by Paint.", list.Idle[0].Note);
        Assert.Equal(new Message("a still runs", "In use by Paint.", Tone.Warn), Told);
    }

    [Fact]
    public async Task Several_failures_share_one_message()
    {
        (_stopper.Problems["a"], _stopper.Problems["b"]) = ("First.", "Second.");
        await List(Sample.Service("a"), Sample.Service("b")).StopAllAsync();
        Assert.Equal(new Message("They still run", "First.", Tone.Warn), Told);
    }

    [Theory]
    [InlineData(1, "Stopped 2", "1 still runs, see the note there.")]
    [InlineData(2, "Stopped a", "2 still run, see the note there.")]
    public async Task A_partial_success_counts_the_rest(int failures, string title, string rest)
    {
        foreach (var name in new[] { "c", "b" }.Take(failures)) _stopper.Problems[name] = "Refused.";
        await List(Sample.Service("a"), Sample.Service("b"), Sample.Service("c")).StopAllAsync();
        Assert.Equal((title, Tone.Warn), (Told.Title, Told.Tone));
        Assert.EndsWith($" free again. {rest}", Told.Text);
    }

    [Fact]
    public async Task An_unknown_program_is_only_stopped_after_asking()
    {
        var dialog = new FakeDialog(answer: false);
        var list = List(dialog, Sample.Program("tool"));
        await list.StopAsync(list.Others[0]);
        var question = Assert.Single(dialog.Asked);
        Assert.Equal(("Stop tool?", "Stop"), (question.Title, question.Button));
        Assert.Equal("Stellwerk does not know this program. If it holds unsaved work, that work is lost.", question.Text);
        Assert.Equal(("tool", @"C:\tool.exe"), (question.Lines[0].Title, question.Lines[0].Detail));
        Assert.Empty(_stopper.Asked);
        Assert.Single(list.Others);
    }

    [Fact]
    public async Task Known_things_are_stopped_without_asking()
    {
        var dialog = new FakeDialog(answer: false);
        var list = List(dialog, Sample.Service("a"));
        await list.StopAsync(list.Idle[0]);
        Assert.Empty(dialog.Asked);
        Assert.Equal(["a"], _stopper.Asked);
    }

    [Fact]
    public async Task An_unknown_program_can_be_started_again()
    {
        var list = List(Sample.Program("tool"));
        await list.StopAsync(list.Others[0]);
        Assert.Empty(list.Others);
        Assert.Equal(new Message("Stopped tool", $"{Format.Bytes(30 * Sample.Megabyte)} free again.", ActionText: "Start again"), Told);
    }

    [Theory]
    [InlineData(true, "Start again")]
    [InlineData(false, "")]
    public async Task A_known_program_is_only_offered_again_if_people_open_it_themselves(bool isApp, string action)
    {
        var list = List(Sample.Program("tool", RunState.Idle, Sample.Rule("tool", isApp)));
        await list.StopAsync(list.Idle[0]);
        Assert.Equal(action, Told.ActionText);
    }

    [Fact]
    public async Task What_comes_right_back_gets_a_note()
    {
        var list = List(Sample.Service("a"));
        await list.StopAllAsync();
        list.Show([Sample.Service("a"), Sample.Service("b")]);
        Assert.Equal(["Something started it again right after you stopped it.", ""], list.Idle.Select(r => r.Note));
    }

    [Fact]
    public async Task A_look_from_before_the_stop_does_not_bring_it_back()
    {
        var item = Sample.Service("a");
        var list = List(item);
        await list.StopAllAsync();
        list.Show([item]);
        Assert.Empty(list.Idle);
    }

    [Fact]
    public async Task A_stopper_that_breaks_does_not_leave_rows_waiting()
    {
        _stopper.OnStop = () => throw new InvalidOperationException("No answer");
        var list = List(Sample.Service("a"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => list.StopAsync(list.Idle[0]));
        Assert.False(list.Idle[0].IsStopping);
        Assert.True(list.CanStopAll);
    }
}
