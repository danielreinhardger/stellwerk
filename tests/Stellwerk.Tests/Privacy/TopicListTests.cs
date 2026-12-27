using Stellwerk.Common;
using Stellwerk.Core.Topics;
using Stellwerk.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

public sealed class TopicListTests : IDisposable
{
    readonly TestShell _shell = new(FakeOperation.Id);
    readonly TopicList _topics;

    public TopicListTests() => _topics = new(_shell.Worker, Read);

    public void Dispose() => _shell.Dispose();

    /// <summary>Every topic has the same three parts, and the first one is off from the start.</summary>
    IReadOnlyList<(Topic, IReadOnlyList<TopicPart>)> Read() =>
        [.. TopicCatalog.Topics.Select(topic => (topic, (IReadOnlyList<TopicPart>)
            [Part(PartKind.Service, topic.Id, "first"), Part(PartKind.App, topic.Id, "second"), Part(PartKind.Task, topic.Id, "third")]))];

    TopicPart Part(PartKind kind, string topic, string name)
    {
        var target = $"{topic} {name}";
        var isOff = name == "first" || _shell.Operation.State.GetValueOrDefault(target) == "off";
        return new(kind, name, "Automatic", isOff, () => FakeOperation.Plan(target, "off"));
    }

    [Fact]
    public async Task Each_card_says_how_much_is_off()
    {
        Assert.Equal(["Telemetry", "Phone and contacts", "Location", "OneDrive"], _topics.Cards.Select(c => c.Title));
        Assert.All(_topics.Cards, card => Assert.True(card is { State: "", CanTurnOff: false }));
        await _topics.RefreshAsync();
        Assert.All(_topics.Cards, card => Assert.True(card is { State: "1 of 3 off", Tone: Tone.None, CanTurnOff: true }));
    }

    [Fact]
    public async Task Turning_off_asks_first_and_changes_what_is_still_on()
    {
        await _topics.RefreshAsync();
        await _topics.TurnOffAsync(_topics.Cards[2]);
        var question = Assert.Single(_shell.Dialog.Asked);
        Assert.Equal(("Turn off location?", "Turn off"), (question.Title, question.Button));
        Assert.StartsWith("You lose: The time zone", question.Text);
        Assert.Contains("undo brings them back without their data", question.Text);
        Assert.Equal([("second", "App, will be uninstalled"), ("third", "Scheduled task, on → off")],
            question.Lines.Select(line => (line.Title, line.Detail)));
        Assert.Equal(["apply location second", "apply location third"], _shell.Operation.Calls);
        Assert.True(_topics.Cards[2] is { State: "Off", Tone: Tone.Good, HasMore: false, CanTurnOff: false });
        Assert.Equal("1 of 3 off", _topics.Cards[0].State);
        var set = Assert.Single(_shell.Journal.Read().Sets);
        Assert.Equal(("Privacy", "Turn off location", true), (set.Area, set.Title, set.CanUndo));
    }

    [Fact]
    public async Task A_name_keeps_its_capitals()
    {
        await _topics.RefreshAsync();
        await _topics.TurnOffAsync(_topics.Cards[3]);
        Assert.Equal("Turn off OneDrive?", Assert.Single(_shell.Dialog.Asked).Title);
    }

    [Fact]
    public async Task A_no_changes_nothing()
    {
        await _topics.RefreshAsync();
        _shell.Dialog.Answer = false;
        await _topics.TurnOffAsync(_topics.Cards[0]);
        Assert.Empty(_shell.Operation.Calls);
        Assert.Equal("1 of 3 off", _topics.Cards[0].State);
    }

    [Fact]
    public async Task What_does_not_work_stays_open()
    {
        await _topics.RefreshAsync();
        _shell.Operation.Broken.Add("telemetry third");
        await _topics.TurnOffAsync(_topics.Cards[0]);
        Assert.Equal("Turned off telemetry, but 1 of 2 did not work", _shell.Messages.Title);
        Assert.True(_topics.Cards[0] is { State: "2 of 3 off", CanTurnOff: true });
    }

    [Fact]
    public async Task Nothing_can_be_turned_off_while_something_runs()
    {
        await _topics.RefreshAsync();
        var end = new TaskCompletionSource<Stellwerk.Shell.Message?>();
        var work = _shell.Worker.DoAsync("Something else", () => end.Task);
        Assert.DoesNotContain(_topics.Cards, card => card.CanTurnOff);
        end.SetResult(null);
        await work;
        Assert.All(_topics.Cards, card => Assert.True(card.CanTurnOff));
    }

    [Fact]
    public async Task The_details_list_the_parts_by_kind()
    {
        await _topics.RefreshAsync();
        var details = _topics.Cards[0].Details!;
        await details.RefreshAsync();
        Assert.Equal(["You lose", "Uninstalls", "Stops running", "Already off"], details.Facts!.Select(f => f.Label));
        Assert.Equal(["second", "third", "first"], details.Facts!.Skip(1).Select(f => f.Text));
    }
}
