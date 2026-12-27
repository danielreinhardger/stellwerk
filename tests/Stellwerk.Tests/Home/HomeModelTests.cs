using Stellwerk.Core.Changes;
using Stellwerk.Core.Running;
using Stellwerk.Core.Updates;
using Stellwerk.Home;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Home;

public class HomeModelTests
{
    readonly FakePc _pc = new();
    readonly FakeNavigator _navigator = new();
    readonly HomeModel _home;

    public HomeModelTests()
    {
        var (ui, dialog, messages) = (new SameThread(), new FakeDialog(), new MessageBar());
        var journal = new Journal(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        var log = new ActivityLog(ui);
        var worker = new Worker(new Engine(journal, [], elevator: null), dialog, messages, log, ui);
        var hints = new HintList(journal, new SharedWindowsUpdate(() => new([], false, "")), dialog, _navigator, () => []);
        var running = new RunningList(new FakeStopper().StopAsync, _ => [], messages, log, dialog);
        var noNotes = new StartNotes(new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())));
        _home = new HomeModel(_pc, running, new PrintSwitch(worker), new AfterStartSwitch(worker, noNotes),
            new AutoStopSwitch(worker), hints, _navigator);
    }

    [Fact]
    public async Task Loading_looks_deeply_and_fills_every_part()
    {
        _pc.OnLook = () => Task.FromResult(Sample.Look(Sample.Service("a")) with { CanSleepDeeply = false });
        await _home.LoadAsync();
        Assert.Equal((1, 1), (_pc.Looks, _pc.DeepLooksAskedFor));
        Assert.Equal("300", _home.Dashboard.Processes.Content.Value);
        Assert.Single(_home.Running.Idle);
        Assert.NotEqual("", _home.AutoStop.Text);
        Assert.Equal("Your CPU never goes into deep sleep", Assert.Single(_home.Hints.Hints).Title);
    }

    [Fact]
    public async Task The_badge_counts_what_nobody_uses()
    {
        var look = Sample.Look(Sample.Service("a"), Sample.Service("b"));
        _pc.OnLook = () => Task.FromResult(look);
        await _home.RefreshAsync();
        Assert.Equal("2", _navigator.Badges[PageId.Home]);
        await _home.StopAsync(_home.Running.Idle[0]);
        Assert.Equal("1", _navigator.Badges[PageId.Home]);
        await _home.StopAllAsync();
        Assert.Equal("", _navigator.Badges[PageId.Home]);
    }

    [Fact]
    public async Task After_stopping_the_next_look_is_a_deep_one()
    {
        _pc.OnLook = () => Task.FromResult(Sample.Look(Sample.Service("a")));
        await _home.RefreshAsync();
        Assert.Equal(0, _pc.DeepLooksAskedFor);
        await _home.StopAllAsync();
        Assert.Equal(1, _pc.DeepLooksAskedFor);
    }

    /// <summary>Otherwise the tiles go on showing for seconds what was there before.</summary>
    [Fact]
    public async Task After_stopping_it_looks_right_away()
    {
        var look = Sample.Look(Sample.Service("a"), Sample.Service("b"));
        _pc.OnLook = () => Task.FromResult(look);
        await _home.RefreshAsync();
        await _home.StopAsync(_home.Running.Idle[0]);
        Assert.Equal(2, _pc.Looks);
        await _home.StopAllAsync();
        Assert.Equal(3, _pc.Looks);
    }

    [Fact]
    public async Task A_look_from_before_the_stop_is_followed_by_another_one()
    {
        _pc.OnLook = () => Task.FromResult(Sample.Look(Sample.Service("a")));
        await _home.RefreshAsync();
        var answer = new TaskCompletionSource<PcLook>();
        _pc.OnLook = () => answer.Task;
        var old = _home.RefreshAsync();
        await _home.StopAllAsync();
        Assert.Equal(2, _pc.Looks);
        answer.SetResult(Sample.Look());
        await old;
        Assert.Equal(3, _pc.Looks);
    }

    [Fact]
    public async Task Looks_never_overlap()
    {
        var answer = new TaskCompletionSource<PcLook>();
        _pc.OnLook = () => answer.Task;
        var first = _home.RefreshAsync();
        await _home.RefreshAsync();
        Assert.Equal(1, _pc.Looks);
        answer.SetResult(Sample.Look());
        await first;
        await _home.RefreshAsync();
        Assert.Equal(2, _pc.Looks);
    }

    [Fact]
    public async Task A_failed_look_is_explained_and_the_next_one_goes_on()
    {
        _pc.OnLook = () => throw new InvalidOperationException("Windows did not return the process list.");
        await _home.RefreshAsync();
        Assert.Equal("Could not read what is running", _home.Running.Headline);
        _pc.OnLook = () => Task.FromResult(Sample.Look());
        await _home.RefreshAsync();
        Assert.Equal("Nothing to stop", _home.Running.Headline);
    }

    [Fact]
    public void Leaving_saves_the_notes()
    {
        _home.Leave();
        Assert.Equal(1, _pc.NotesSaved);
    }
}
