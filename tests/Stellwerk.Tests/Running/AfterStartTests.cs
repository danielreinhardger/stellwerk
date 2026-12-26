using System.Xml.Linq;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

/// <summary>What is closed after a start, with made-up looks and without waiting.</summary>
public class AfterStartTests : TemporaryFolder
{
    static RunningItem Item(string? key, RunState state = RunState.Idle) => new()
    {
        Id = "app:" + key,
        Key = key,
        Name = key ?? "unknown",
        State = state,
        Processes = [Sample.Process(21, 0, "a.exe")],
    };

    readonly List<string> _asked = [];
    readonly HashSet<string> _refusing = [];
    int _looks;

    /// <param name="looks">What each look finds. The last one repeats.</param>
    Task<IReadOnlyList<string>> Run(HashSet<string> chosen, params RunningItem[][] looks) =>
        new AfterStart(() => looks[Math.Min(_looks++, looks.Length - 1)], Stop, () => Task.CompletedTask).RunAsync(chosen);

    Task<IReadOnlyList<StopResult>> Stop(IReadOnlyCollection<RunningItem> items)
    {
        _asked.AddRange(items.Select(i => i.Key!));
        return Task.FromResult<IReadOnlyList<StopResult>>(
            [.. items.Select(i => new StopResult(i, _refusing.Contains(i.Key!) ? "Refused." : null))]);
    }

    [Fact]
    public async Task Closes_only_what_was_chosen_and_nobody_uses()
    {
        var closed = await Run(["a", "b"], [Item("a"), Item("b", RunState.InUse), Item("c"), Item(null, RunState.Unknown)]);
        Assert.Equal(["a"], closed);
        Assert.Equal(["a"], _asked);
        Assert.Equal(AfterStart.Looks + 1, _looks);        // it kept looking, because "b" could still become free
    }

    [Fact]
    public async Task The_first_look_only_serves_to_notice_activity()
    {
        await Run(["a"], [Item("a")], [Item("a", RunState.InUse)]);
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task Late_starters_are_closed_too_and_then_it_ends()
    {
        var closed = await Run(["a", "b"], [Item("a")], [Item("a")], [], [], [Item("b")]);
        Assert.Equal(["a", "b"], closed);
        Assert.Equal(5, _looks);
    }

    [Fact]
    public async Task What_comes_back_is_needed_and_stays()
    {
        await Run(["a", "never"], [Item("a")]);
        Assert.Equal(["a"], _asked);
    }

    [Fact]
    public async Task What_refuses_is_tried_again_and_not_reported_as_closed()
    {
        _refusing.Add("a");
        Assert.Empty(await Run(["a"], [Item("a")]));
        Assert.Equal(AfterStart.Looks, _asked.Count);
    }

    [Fact]
    public async Task Without_a_choice_nothing_happens()
    {
        Assert.Empty(await Run([], [Item("a")]));
        Assert.Empty(_asked);
    }

    [Fact]
    public void Runs_with_the_normal_rights_of_one_user_after_signing_in()
    {
        const string me = "S-1-5-21-1-2-3-1001";
        var xml = XDocument.Parse(AfterStart.TaskXml(@"C:\Program Files\s.exe", me));
        string[] Values(string name) => [.. xml.Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value)];
        Assert.Equal([me, me], Values("UserId"));       // who signs in, and whose rights it gets
        Assert.Equal(("LeastPrivilege", "InteractiveToken"), (Values("RunLevel").Single(), Values("LogonType").Single()));
        Assert.Equal(("PT1M", "PT10M", "--after-start"),
            (Values("Delay").Single(), Values("ExecutionTimeLimit").Single(), Values("Arguments").Single()));
    }

    [Fact]
    public void The_helper_refuses_a_user_id_that_is_none()
    {
        var item = AfterStartOperation.Plan(on: true);
        Assert.Equal(Account.Me, item.Data["user"]);
        item.Data["user"] = "x</UserId><RunLevel>HighestAvailable</RunLevel>";
        Assert.Throws<ArgumentException>(() => new AfterStartOperation().Apply(item, NoObserver.Progress(item)));
    }

    /// <summary>Otherwise a forged record would turn on what the history says it turned on, and the user wants to turn off.</summary>
    [Theory]
    [InlineData("on", "on")]
    [InlineData("off", "off")]
    [InlineData(null, "on")]
    public void Undo_is_always_the_opposite(string? before, string after)
    {
        var item = AfterStartOperation.Plan(on: true);
        (item.Before, item.After) = (before, after);
        Assert.Throws<InvalidOperationException>(() => new AfterStartOperation().Undo(item, NoObserver.Progress(item)));
    }

    [Fact]
    public void The_choice_and_the_report_survive_a_restart()
    {
        var notes = new StartNotes(new(Folder));
        Assert.Empty(notes.Chosen);         // nothing is closed that nobody chose
        Assert.Null(notes.Last);

        notes.Chosen = ["service:WSLService"];
        notes.Last = new(new(2026, 12, 25, 8, 0, 0), ["service:WSLService"]);
        var again = new StartNotes(new(Folder));
        Assert.Equal(["service:WSLService"], again.Chosen);
        Assert.Equal(["service:WSLService"], again.Last!.Closed);

        Write("after-start.json", "{ half a");
        Assert.Empty(again.Chosen);
    }

    [Fact]
    public void Every_key_has_a_name_and_unknown_ones_have_none()
    {
        Assert.Equal("Hyper-V virtual machines", Closable.NameOf("SERVICE:VMCOMPUTE"));
        Assert.Null(Closable.NameOf("service:RpcSs"));
        Assert.Null(Closable.NameOf("program:explorer"));
    }
}
