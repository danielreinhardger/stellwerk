using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Shell;

/// <summary>What the page and the message show while several changes are made one after the other.</summary>
public sealed class BatchTests : IDisposable
{
    sealed class Row(string title) : IBatchRow
    {
        public string Title => title;
        public List<(Phase, string)> Shown { get; } = [];
        public void Show(Phase phase, string state) => Shown.Add((phase, state));
    }

    readonly TestShell _shell = new();
    readonly List<string> _texts = [];

    public BatchTests() => _shell.Messages.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName == nameof(MessageBar.Text)) _texts.Add(_shell.Messages.Text);
    };

    public void Dispose() => _shell.Dispose();

    void StopDuring(string target, bool fails = false) => _shell.Operation.OnStep = item =>
    {
        if (item.Target != target) return;
        _shell.Messages.RunAction();
        if (fails) throw new InvalidOperationException("broken");
    };

    [Fact]
    public async Task Rows_show_how_far_each_one_is()
    {
        _shell.Operation.OnStep = item =>
        {
            if (item.Target == "b") throw new InvalidOperationException("broken");
        };
        Row[] rows = [new("First"), new("Second")];
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"), rows);
        Assert.Equal([(Phase.Waiting, "Waiting"), (Phase.Working, "Changing"), (Phase.Done, "Done")], rows[0].Shown);
        Assert.Equal([(Phase.Waiting, "Waiting"), (Phase.Working, "Changing"), (Phase.Failed, "Failed")], rows[1].Shown);
    }

    [Fact]
    public async Task The_message_counts_the_steps()
    {
        var progress = new List<double>();
        _shell.Operation.OnStep = _ => progress.Add(_shell.Messages.Progress);
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"), [new Row("First"), new Row("Second")]);
        Assert.Equal([0, 0.5], progress);
        Assert.Equal(
            ["Noting the present versions, so you can undo this…", "1 of 2: First, changing…", "2 of 2: Second, changing…"],
            _texts.Where(text => text.EndsWith('…')));
        Assert.True(_shell.Messages is { ShowsProgress: false, Progress: 0, ActionText: "Undo" });
    }

    [Fact]
    public async Task Without_rows_the_message_uses_the_names_of_the_items()
    {
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"));
        Assert.Contains("2 of 2: B, changing…", _texts);
    }

    [Fact]
    public async Task A_single_change_cannot_be_stopped_and_shows_the_log()
    {
        _shell.Operation.OnStep = _ =>
            Assert.True(_shell.Messages is { ShowsProgress: false, ActionText: "", Text: "Applying: A" });
        Assert.True(await _shell.Worker.ApplyAsync(_shell.Plan("Change a", "a")));
    }

    [Fact]
    public async Task Stopping_finishes_the_present_step_and_leaves_the_rest()
    {
        StopDuring("a");
        var rows = new Row[] { new("First"), new("Second"), new("Third") };
        Assert.True(await _shell.Worker.ApplyAsync(_shell.Plan("Change all", "a", "b", "c"), rows));
        Assert.Equal(["a"], _shell.Operation.State.Keys);
        Assert.Equal((Phase.Done, "Done"), rows[0].Shown[^1]);
        Assert.Equal((Phase.Waiting, "Waiting"), Assert.Single(rows[1].Shown));
        Assert.Contains("Stops as soon as the present step is finished…", _texts);
        Assert.Equal(("Stopped after 1 of 3", "The rest was left as it was.", Tone.Warn), Message());
    }

    [Fact]
    public async Task Stopping_does_not_hide_what_failed()
    {
        StopDuring("a", fails: true);
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"));
        Assert.Equal(("Stopped after 1 of 2", "1 did not work. The rest was left as it was.", Tone.Warn), Message());
    }

    [Fact]
    public async Task Stopping_during_the_last_step_changes_nothing()
    {
        StopDuring("b");
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"));
        Assert.Equal("Changed both", _shell.Messages.Title);
    }

    /// <summary>With administrator rights all of them are one block, and only the log tells how far it is.</summary>
    [Fact]
    public async Task A_block_for_the_helper_shows_the_same_from_its_log()
    {
        _shell.Operation.Protected.UnionWith(["a", "b"]);
        _shell.Operation.Broken.Add("a");
        Row[] rows = [new("First"), new("Second")];
        await _shell.Worker.ApplyAsync(_shell.Plan("Change both", "a", "b"), rows);
        Assert.Equal(["Windows asks for your approval…", "1 of 2: First, changing…", "2 of 2: Second, changing…"],
            _texts.Where(text => text.EndsWith('…')));
        Assert.Equal((Phase.Failed, "Failed"), rows[0].Shown[^1]);
        Assert.Equal((Phase.Done, "Done"), rows[1].Shown[^1]);
        Assert.Equal(2, rows[1].Shown.Count(shown => shown.Item1 is Phase.Waiting or Phase.Working));
    }

    (string Title, string Text, Tone Tone) Message() => (_shell.Messages.Title, _shell.Messages.Text, _shell.Messages.Tone);
}
