using Stellwerk.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Home;

namespace Stellwerk.Tests.Home;

public class RunningRowTests
{
    static RunningRow Row(RunningItem item) => new(item, _ => []);

    [Fact]
    public void An_idle_entry_says_what_it_is_for_and_when_it_returns()
    {
        var row = Row(Sample.Service("Scanner"));
        Assert.Equal(("Scanner", "Scanner does something. It comes back.", true), (row.Title, row.Detail, row.CanStop));
        Assert.Equal(Format.Bytes(20 * Sample.Megabyte), row.Memory);
    }

    [Fact]
    public void The_tooltip_adds_up_all_processes_and_follows_every_look()
    {
        var item = Sample.Service("Scanner");
        var row = Row(item);
        Assert.Equal($"Memory: 20 MB\nThreads: 700\nHandles: {Format.Number(1500)}", row.Usage);

        row.Update(item with { Processes = [item.Processes[0], item.Processes[0] with { Pid = 3 }] });
        Assert.Equal($"Memory: 40 MB\nThreads: {Format.Number(1400)}\nHandles: {Format.Number(3000)}", row.Usage);
    }

    [Fact]
    public void An_entry_that_shares_its_process_claims_no_memory()
    {
        var row = Row(Sample.Service("Network") with { SharedWith = 11 });
        Assert.Equal("", row.Memory);
        Assert.Equal("Process: shared with 11 other services", row.Usage);
        Assert.True(row.CanStop);
    }

    [Fact]
    public void An_entry_in_use_says_by_whom_and_cannot_be_stopped()
    {
        var row = Row(Sample.Service("Scanner", RunState.InUse) with { By = new("Paint", null) });
        Assert.Equal(("Used by Paint", false), (row.Detail, row.CanStop));
    }

    [Fact]
    public void An_entry_that_refuses_to_stop_says_so()
    {
        var row = Row(Sample.Service("Gaming", RunState.Fixed));
        Assert.Equal(("Refuses to stop. It ends at the next restart.", false), (row.Detail, row.CanStop));
    }

    [Theory]
    [InlineData(0, "t")]
    [InlineData(-3, "g")]
    public void An_unknown_program_says_since_when_it_runs(int days, string format)
    {
        var since = DateTime.Today.AddDays(days);
        var item = Sample.Program("tool");
        var row = Row(item with { Processes = [item.Processes[0] with { Created = since }] });
        Assert.Equal($"Part of something  ·  running since {since.ToString(format)}", row.Detail);
        Assert.True(row.CanStop);
    }

    [Fact]
    public void The_symbol_comes_from_the_list_or_from_the_kind()
    {
        Assert.Equal(Glyphs.Clock, Row(Sample.Service("a") with { Glyph = "E823" }).Glyph);
        Assert.Equal(Glyphs.Services, Row(Sample.Service("a")).Glyph);
        Assert.Equal(Glyphs.Program, Row(Sample.Program("a")).Glyph);
    }

    [Fact]
    public async Task Details_are_about_the_latest_look()
    {
        var row = new RunningRow(Sample.Service("Scanner"), item => [new("State", item.State.ToString())]);
        row.Update(Sample.Service("Scanner", RunState.InUse));
        await row.Details!.RefreshAsync();
        Assert.Equal([new Fact("State", "InUse")], row.Details.Facts);
    }

    [Fact]
    public void Open_details_are_looked_up_again_but_not_at_every_look()
    {
        var lookUps = 0;
        var row = new RunningRow(Sample.Service("Scanner"), _ =>
        {
            Interlocked.Increment(ref lookUps);
            return [];
        });
        row.Update(row.Item);
        Assert.Equal(0, lookUps);

        row.Details!.IsOpen = true;
        row.Update(row.Item);
        row.Update(row.Item);
        Assert.True(SpinWait.SpinUntil(() => lookUps == 2, TimeSpan.FromSeconds(10)));
        Assert.False(SpinWait.SpinUntil(() => lookUps > 2, TimeSpan.FromMilliseconds(200)));
    }
}
