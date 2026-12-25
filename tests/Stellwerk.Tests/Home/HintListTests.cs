using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Updates;
using Stellwerk.Home;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Home;

public class HintListTests
{
    static readonly WindowsUpdateState NothingPending = new([], RebootRequired: false, "25H2 (build 26200.1)");

    readonly FakeDialog _dialog = new();
    readonly FakeNavigator _navigator = new();

    /// <summary>The undo records are empty, so nothing on this PC counts as changed back.</summary>
    HintList List(WindowsUpdateState? windows = null, Func<IReadOnlyCollection<WingetRow>>? programs = null) => new(
        new Journal(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())), new SharedWindowsUpdate(() => windows ?? NothingPending),
        _dialog, _navigator, programs ?? (() => []));

    static WingetRow Update(string name) => new(name, name, "1", "2", "winget");
    static SettingRule Setting(string title) => new(title, title, "", "", "", []);

    PageId Follow(Hint hint)
    {
        hint.Open();
        return _navigator.Visited[^1];
    }

    [Fact]
    public async Task Nothing_to_tell_leaves_the_list_empty()
    {
        var list = List();
        await list.LookAsync(canSleepDeeply: true);
        Assert.Empty(list.Hints);
        Assert.Empty(_navigator.Badges);
    }

    [Theory]
    [InlineData(1, "1 service changed back since your last tuning", "a. Updates often reset these.")]
    [InlineData(2, "2 services changed back since your last tuning", "a, b. Updates often reset these.")]
    public void Services_that_changed_back_are_named(int count, string title, string detail)
    {
        var list = List();
        list.ShowServices([.. new[] { "a", "b" }.Take(count).Select(name => new ServiceRule(name, "Manual", ""))]);
        var hint = Assert.Single(list.Hints);
        Assert.Equal((title, detail, Tone.Warn), (hint.Title, hint.Detail, hint.Tone));
        Assert.Equal(PageId.Services, Follow(hint));
    }

    [Theory]
    [InlineData(1, "1 Windows setting changed back since you set it", "a. Updates often reset these.")]
    [InlineData(2, "2 Windows settings changed back since you set them", "a, b. Updates often reset these.")]
    public void Settings_that_changed_back_are_named(int count, string title, string detail)
    {
        var list = List();
        list.ShowSettings([.. new[] { "a", "b" }.Take(count).Select(Setting)]);
        var hint = Assert.Single(list.Hints);
        Assert.Equal((title, detail, Tone.Warn), (hint.Title, hint.Detail, hint.Tone));
        Assert.Equal(PageId.Settings, Follow(hint));
    }

    [Fact]
    public async Task A_cpu_without_deep_sleep_gets_an_explanation_in_three_steps()
    {
        var list = List();
        await list.LookAsync(canSleepDeeply: false);
        var hint = Assert.Single(list.Hints);
        Assert.Equal(("Your CPU never goes into deep sleep", Tone.Warn), (hint.Title, hint.Tone));
        hint.Open();
        var question = Assert.Single(_dialog.Asked);
        Assert.Equal(("Let the CPU sleep deeper", "Close", true), (question.Title, question.Button, question.IsInfo));
        Assert.Equal(["Open the BIOS", "Look for C-States", "Check it here"], question.Lines.Select(l => l.Title));
        Assert.Empty(_navigator.Visited);
    }

    [Theory]
    [InlineData(1, "1 program update available")]
    [InlineData(2, "2 program updates available")]
    public async Task Program_updates_are_counted(int count, string title)
    {
        var list = List(programs: () => [.. new[] { "a", "b" }.Take(count).Select(Update)]);
        await list.LookAsync(canSleepDeeply: true);
        var hint = Assert.Single(list.Hints);
        Assert.Equal((title, "You choose which ones to install.", Tone.None), (hint.Title, hint.Detail, hint.Tone));
        Assert.Equal(PageId.Updates, Follow(hint));
    }

    [Fact]
    public async Task Without_winget_there_is_no_hint()
    {
        var list = List(programs: () => throw new InvalidOperationException("winget is missing"));
        await list.LookAsync(canSleepDeeply: true);
        Assert.Empty(list.Hints);
    }

    [Fact]
    public async Task A_failing_windows_update_goes_first_and_marks_the_page()
    {
        var failing = new PendingUpdate("KB1", Optional: false, "0x80070005");
        var list = List(new([failing], RebootRequired: true, "25H2"), programs: () => [Update("a")]);
        await list.LookAsync(canSleepDeeply: false);
        Assert.Equal(3, list.Hints.Count);
        var hint = list.Hints[0];
        Assert.Equal(("A Windows update keeps failing", "KB1. Failed last time (0x80070005).", Tone.Bad),
            (hint.Title, hint.Detail, hint.Tone));
        Assert.Equal("!", _navigator.Badges[PageId.Updates]);
        Assert.Equal(PageId.Updates, Follow(hint));
    }

    [Fact]
    public async Task A_restart_that_is_due_goes_first()
    {
        var list = List(NothingPending with { RebootRequired = true });
        await list.LookAsync(canSleepDeeply: false);
        var hint = list.Hints[0];
        Assert.Equal(("Restart to finish an update", "Windows 25H2 (build 26200.1)", Tone.Warn), (hint.Title, hint.Detail, hint.Tone));
        Assert.Empty(_navigator.Badges);
    }

    [Fact]
    public async Task It_does_not_look_again_right_away()
    {
        var questions = 0;
        var list = List(programs: () =>
        {
            questions++;
            return [Update("a")];
        });
        await list.LookAsync(canSleepDeeply: true);
        await list.LookAsync(canSleepDeeply: true);
        Assert.Equal(1, questions);
        Assert.Single(list.Hints);
    }
}
