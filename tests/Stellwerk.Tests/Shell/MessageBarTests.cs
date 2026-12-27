using System.Diagnostics;
using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class MessageBarTests
{
    readonly MessageBar _bar = new();

    [Fact]
    public async Task Messages_close_by_themselves_unless_they_still_matter()
    {
        var (withButton, error, replaced, busy) = (new MessageBar(), new MessageBar(), new MessageBar(), new MessageBar());
        var read = new MessageBar();
        replaced.Show(new("Old"));
        await Task.Delay(TimeSpan.FromSeconds(1));
        _bar.Show(new("Done"));
        withButton.Show(new("Done", ActionText: "Look"));
        error.Show(new("Broken", Tone: Tone.Bad));
        replaced.Show(new("New", ActionText: "Look"));
        busy.Show(new("Done"));
        busy.Begin("Next");
        read.Show(new("Done"));
        read.ShowsDetails = true;       // someone reads the details

        var clock = Stopwatch.StartNew();
        while (_bar.IsOpen && clock.Elapsed < TimeSpan.FromSeconds(9)) await Task.Delay(20);
        Assert.False(_bar.IsOpen);
        Assert.InRange(clock.Elapsed.TotalSeconds, 5.5, 9);
        Assert.All([withButton, error, replaced, busy, read], bar => Assert.True(bar.IsOpen));
    }

    [Fact]
    public void A_button_works_once_and_closes_the_message()
    {
        var clicks = 0;
        _bar.Show(new("Done", ActionText: "Look", Action: () => clicks++));
        _bar.RunAction();
        _bar.RunAction();
        Assert.Equal(1, clicks);
        Assert.True(_bar is { IsOpen: false, ActionText: "" });
    }

    [Fact]
    public void A_button_may_show_the_next_message()
    {
        _bar.Show(new("Done", ActionText: "More", Action: () => _bar.Show(new("Next", ActionText: "Again"))));
        _bar.RunAction();
        Assert.True(_bar is { IsOpen: true, Title: "Next", ActionText: "Again" });
    }

    [Fact]
    public void A_button_of_a_run_leaves_the_message_open()
    {
        _bar.Begin("Working");
        _bar.FollowSteps("Beginning", "Stop", () => _bar.Text = "Stopping");
        Assert.True(_bar is { ShowsProgress: true, Text: "Beginning", ActionText: "Stop" });
        _bar.RunAction();
        Assert.True(_bar is { IsOpen: true, IsBusy: true, Text: "Stopping", ActionText: "" });
    }

    [Fact]
    public void A_run_starts_without_leftovers_and_ends_without_any()
    {
        _bar.Show(new("Broken", "It fell over", Tone.Bad, "Help"));
        _bar.Begin("Working");
        Assert.True(_bar is { IsOpen: true, IsBusy: true, Title: "Working", Text: "", Tone: Tone.None, ActionText: "" });
        _bar.FollowSteps("Beginning", "Stop", () => { });
        _bar.Progress = 0.5;
        _bar.End();
        Assert.True(_bar is { IsOpen: false, IsBusy: false, ShowsProgress: false, Progress: 0 });
    }

    [Fact]
    public void The_next_message_does_not_keep_the_results_of_the_last_one()
    {
        _bar.Show(new("Stopped 1", Results: [new("a", "", null, "20 MB")]));
        Assert.Equal("a", Assert.Single(_bar.Results).Name);
        _bar.Show(new("Done"));
        Assert.Empty(_bar.Results);
    }

    /// <summary>Otherwise someone has to look for the reason, and the message closes by itself meanwhile.</summary>
    [Fact]
    public void Problems_open_the_details_but_only_for_their_own_message()
    {
        _bar.Show(new("Done", Results: [new("a", "", null)]));
        Assert.False(_bar.ShowsDetails);
        _bar.Show(new("Changed 2", Tone: Tone.Warn, Results: [new("a", "", null, Problem: "broken")]));
        Assert.True(_bar.ShowsDetails);
        _bar.PrefersLog = true;
        _bar.Begin("Next");
        Assert.True(_bar is { ShowsDetails: false, PrefersLog: false });

        _bar.ShowsDetails = true;       // the user wants to see them
        _bar.Show(new("Changed 2", Tone: Tone.Warn, Results: [new("a", "", null, Problem: "broken")]));
        _bar.Begin("Next");
        Assert.True(_bar.ShowsDetails);
    }

    /// <summary>Who opened it wants to read along, also when the next step begins and when the result is there.</summary>
    [Fact]
    public void An_open_log_stays_open_from_one_message_to_the_next()
    {
        _bar.Begin("First step");
        _bar.ShowsDetails = true;
        _bar.End();
        _bar.Begin("Second step");
        Assert.True(_bar.ShowsDetails);
        _bar.End();
        _bar.Show(new("Done"));
        Assert.True(_bar.ShowsDetails);
    }
}
