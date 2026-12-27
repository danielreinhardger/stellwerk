using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Shell;

public sealed class WorkerTests : IDisposable
{
    const string UndoHint = "You can undo this under History.";
    readonly TestShell _shell = new();
    readonly Question _question = new("Change it?", "", "Change", []);

    public void Dispose() => _shell.Dispose();

    Worker Worker => _shell.Worker;
    MessageBar Messages => _shell.Messages;

    void BreakOn(params string[] targets) => _shell.Operation.OnStep = item =>
    {
        if (targets.Contains(item.Target)) throw new InvalidOperationException(item.Target + " is broken");
    };

    void AssertMessage(string title, string text, Tone tone) =>
        Assert.Equal((title, text, tone, true, false), (Messages.Title, Messages.Text, Messages.Tone, Messages.IsOpen, Messages.IsBusy));

    [Fact]
    public async Task A_second_job_is_refused_while_the_first_one_runs()
    {
        var end = new TaskCompletionSource<Message?>();
        var first = Worker.DoAsync("First", () => end.Task);
        Assert.True(Worker.IsBusy);
        Assert.True(Messages is { IsOpen: true, IsBusy: true, Title: "First" });

        Assert.False(await Worker.DoAsync("Second", () => throw new InvalidOperationException("must not run")));
        Assert.False(await Worker.ApplyAsync(_shell.Plan("Third", "a")));
        Assert.False(await Worker.ReviewAndApplyAsync(_shell.Plan("Fourth", "a"), _question));
        Assert.Empty(_shell.Dialog.Asked);
        Assert.Empty(_shell.Operation.State);
        Assert.Equal("First", Messages.Title);

        end.SetResult(null);
        Assert.True(await first);
        Assert.True(Worker.IsIdle);
        Assert.False(Messages.IsOpen);
    }

    [Fact]
    public async Task A_failure_is_shown_and_logged()
    {
        Assert.False(await Worker.DoAsync("Getting it", () => throw new InvalidOperationException("No network")));
        AssertMessage("Getting it did not work", "No network", Tone.Bad);
        Assert.Contains("FAILED: No network", _shell.Log.Lines.Select(l => l.Text));
    }

    [Theory]
    [InlineData(Tone.Good, true)]
    [InlineData(Tone.Warn, true)]
    [InlineData(Tone.Bad, false)]
    public async Task Work_can_tell_how_it_went(Tone tone, bool worked)
    {
        Assert.Equal(worked, await Worker.DoAsync("Looking", () => Task.FromResult<Message?>(new("Found", "3 things", tone))));
        AssertMessage("Found", "3 things", tone);
    }

    [Fact]
    public async Task The_message_shows_the_last_line_of_the_log_while_something_runs()
    {
        await Worker.DoAsync("Getting it", () =>
        {
            _shell.Log.Write("  half of it  ");
            _shell.Log.Write(" ");
            Assert.Equal("half of it", Messages.Text);
            return Task.FromResult<Message?>(new("Got it"));
        });
        _shell.Log.Write("later");
        Assert.Equal("", Messages.Text);
    }

    [Fact]
    public async Task Pages_hear_when_a_job_begins_and_ends()
    {
        var states = new List<bool>();
        Worker.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Worker.IsIdle)) states.Add(Worker.IsIdle);
        };
        await Worker.DoAsync("Something", () => Task.FromResult<Message?>(null));
        Assert.Equal([false, true], states);
    }

    [Fact]
    public async Task Finished_comes_after_every_job_that_ran()
    {
        var idleWhenFinished = new List<bool>();
        Worker.Finished += () => idleWhenFinished.Add(Worker.IsIdle);
        await Worker.DoAsync("Works", () => Task.FromResult<Message?>(null));
        await Worker.DoAsync("Fails", () => throw new InvalidOperationException("broken"));
        _shell.Dialog.Answer = false;
        await Worker.ReviewAndApplyAsync(_shell.Plan("Declined", "a"), _question);
        Assert.Equal([true, true], idleWhenFinished);
    }

    [Fact]
    public async Task Nothing_changes_when_the_user_says_no()
    {
        _shell.Dialog.Answer = false;
        Assert.False(await Worker.ReviewAndApplyAsync(_shell.Plan("Change a", "a"), _question));
        Assert.Same(_question, Assert.Single(_shell.Dialog.Asked));
        Assert.Empty(_shell.Operation.State);
        Assert.Empty(_shell.Journal.Read().Sets);
        Assert.False(Messages.IsOpen);
    }

    [Fact]
    public async Task Nobody_is_asked_about_nothing()
    {
        Assert.False(await Worker.ReviewAndApplyAsync(_shell.Plan("Nothing"), _question));
        Assert.Empty(_shell.Dialog.Asked);
    }

    [Fact]
    public async Task An_approved_change_is_applied_and_can_be_undone()
    {
        Assert.True(await Worker.ReviewAndApplyAsync(_shell.Plan("Change a", "a"), _question));
        Assert.Equal("new", _shell.Operation.State["a"]);
        AssertMessage("Changed a", UndoHint, Tone.Good);

        Assert.True(await Worker.UndoAsync(Assert.Single(_shell.Journal.Read().Sets)));
        Assert.Equal("old", _shell.Operation.State["a"]);
        AssertMessage("Undone: Change a", "", Tone.Good);
    }

    [Fact]
    public async Task Undo_is_not_promised_for_a_run_without_a_record()
    {
        var preview = _shell.Plan("Preview", "a");
        preview.Journaled = false;
        await Worker.ApplyAsync(preview);
        AssertMessage("Done: Preview", "", Tone.Good);
        Assert.Equal("", Messages.ActionText);
    }

    [Fact]
    public async Task Notes_replace_the_hint_and_are_told_once()
    {
        _shell.Operation.OnStep = item => item.Message = item.Target switch
        {
            "a" or "b" => "Restart Windows.",
            "c" => "Sign in again.",
            _ => "Too much to read.",
        };
        await Worker.ApplyAsync(_shell.Plan("Change it", "a", "b", "c", "d"));
        AssertMessage("Changed it", "Restart Windows. Sign in again.", Tone.Good);
    }

    [Theory]
    [InlineData("Changed it, but 1 of 2 did not work", "b is broken", Tone.Warn, "b")]
    [InlineData("Change it did not work", "The list says why.", Tone.Bad, "a", "b")]
    public async Task A_failed_step_is_told_with_its_reason(string title, string text, Tone tone, params string[] broken)
    {
        BreakOn(broken);
        Assert.Equal(tone == Tone.Warn, await Worker.ApplyAsync(_shell.Plan("Change it", "a", "b")));
        AssertMessage(title, text, tone);
        Assert.Equal(broken.Select(b => (b.ToUpperInvariant(), b + " is broken")),
            Messages.Results.Take(broken.Length).Select(r => (r.Name, r.Problem)));
    }

    [Fact]
    public async Task Each_result_looks_like_the_thing_in_the_question()
    {
        Entry[] lines = [new() { Title = "First", Glyph = "1" }, new() { Title = "Second" }];
        var question = new Question("Change it?", "", "Change", lines);
        await Worker.ReviewAndApplyAsync(_shell.Plan("Change it", "a", "b"), question);
        Assert.Equal([("First", "1", "new"), ("Second", Glyphs.Program, "new")], Messages.Results.Select(r => (r.Name, r.Glyph, r.Amount)));
    }

    [Fact]
    public async Task A_change_can_be_undone_right_from_its_message()
    {
        var hasReloaded = new TaskCompletionSource();
        Worker.UndoneFromMessage += hasReloaded.SetResult;
        await Worker.ApplyAsync(_shell.Plan("Change it", "a", "b"));
        Assert.Equal("Undo", Messages.ActionText);
        Messages.RunAction();
        await hasReloaded.Task.WaitAsync(TimeSpan.FromSeconds(10));
        AssertMessage("Undone: Change it", "", Tone.Good);
        Assert.Equal([("A", "old"), ("B", "old")], Messages.Results.Select(r => (r.Name, r.Amount)));
    }

    [Fact]
    public async Task An_undo_that_failed_halfway_says_so()
    {
        var changes = _shell.Plan("Change it", "a", "b");
        await Worker.ApplyAsync(changes);
        BreakOn("a");
        Assert.True(await Worker.UndoAsync(changes));
        AssertMessage("Undone: Change it, but 1 of 2 did not work", "a is broken", Tone.Warn);
    }

    [Fact]
    public async Task Undo_names_the_newer_change_that_stands_in_the_way()
    {
        var older = _shell.Plan("Older", "a");
        older.Time = DateTime.Now.AddMinutes(-5);
        await Worker.ApplyAsync(older);
        await Worker.ApplyAsync(_shell.Plan("Newer", "a"));
        Assert.False(await Worker.UndoAsync(older));
        Assert.Equal("Undo: Older did not work", Messages.Title);
        Assert.StartsWith("\"Newer\"", Messages.Text);
    }
}
