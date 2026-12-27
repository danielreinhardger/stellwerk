using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Services;

/// <summary>Nothing here has the rights to change Wi-Fi, and what is refused is refused before anything is tried.</summary>
public class WifiOperationTests
{
    readonly WifiOperation _withCable = new(() => true), _withoutCable = new(() => false);

    static ChangeItem Item(string target = WifiState.Service, string before = "Automatic", string after = "Disabled") =>
        new() { Op = WifiOperation.Id, Target = target, Before = before, After = after };

    static string Refusal(Action<ChangeItem, StepProgress> way, ChangeItem item) =>
        Assert.Throws<InvalidOperationException>(() => way(item, NoObserver.Progress(item))).Message;

    [Theory]
    [InlineData("Automatic", false, "Automatic")]
    [InlineData("Automatic", true, "Automatic + sync task")]
    [InlineData("Automatic (delayed)", true, "Automatic (delayed) + sync task")]
    [InlineData("Disabled", false, "Disabled")]
    public void A_state_can_be_written_and_read(string start, bool syncs, string text)
    {
        var state = new WifiState(start, syncs);
        Assert.Equal(text, state.ToString());
        Assert.Equal(state, WifiState.Parse(text));
    }

    [Fact]
    public void It_is_only_off_when_the_task_is_off_as_well()
    {
        Assert.Equal(WifiState.Off, new WifiState(StartType.Disabled, Syncs: false));
        Assert.NotEqual(WifiState.Off, new WifiState(StartType.Disabled, Syncs: true));
        Assert.NotEqual(WifiState.Off, new WifiState(StartType.Manual, Syncs: false));
    }

    /// <summary>The page checked it before, but the cable may be gone by now, and any program can write a plan.</summary>
    [Fact]
    public void A_PC_without_a_cable_keeps_Wifi()
    {
        var before = WifiState.Read();
        Assert.StartsWith("This PC is not connected by cable", Refusal(_withoutCable.Apply, Item()));
        Assert.Equal(before, WifiState.Read());
    }

    [Theory]
    [InlineData("Dhcp", "Disabled")]
    [InlineData("WlanSvc", "Manual")]
    [InlineData("WlanSvc", "Disabled + sync task")]
    [InlineData("WlanSvc", null)]
    public void A_forged_plan_is_refused(string target, string? after) =>
        Assert.Equal("Stellwerk only turns Wi-Fi off or back to what it was.", Refusal(_withCable.Apply, Item(target, after: after!)));

    [Theory]
    [InlineData("Dhcp", "Disabled")]
    [InlineData("WlanSvc", "Sometimes")]
    [InlineData("WlanSvc", null)]
    public void A_forged_undo_record_is_refused(string target, string? before) =>
        Assert.Equal("Stellwerk only turns Wi-Fi off or back to what it was.", Refusal(_withCable.Undo, Item(target, before!)));

    [Fact]
    public void The_history_tells_what_undo_would_really_change()
    {
        var item = Item(before: "Automatic + sync task");
        item.Label = "Harmless";
        Assert.Equal("Wi-Fi: Automatic + sync task → Disabled", Stellwerk.Core.Operations.LabelOf(item));
    }

    [Fact]
    public void A_plan_turns_it_off_and_needs_approval()
    {
        var item = WifiOperation.Plan();
        Assert.Equal(("wifi", "WlanSvc", "Disabled"), (item.Op, item.Target, item.After));
        Assert.True(_withCable.NeedsAdmin(item));
    }

    [Fact]
    public void Prepare_notes_what_undo_needs()
    {
        if (WifiState.Read() is not { } now) return;        // some editions of Windows have no Wi-Fi
        var item = WifiOperation.Plan();
        _withCable.Prepare([item]);
        Assert.Equal(now.ToString(), item.Before);
        Assert.Equal(WindowsServices.IsRunning(WifiState.Service).ToString(), item.Data["running"]);
    }

    [Fact]
    public void Only_what_Stellwerk_turned_off_can_be_changed_back()
    {
        Assert.False(WifiOperation.WasChangedBack(new([], []), new(StartType.Automatic, Syncs: true)));

        var item = Item();
        item.Status = ItemStatus.Done;
        var history = new ChangeHistory([new ChangeSet { Items = [item] }], []);
        Assert.True(WifiOperation.WasChangedBack(history, new(StartType.Automatic, Syncs: false)));
        Assert.False(WifiOperation.WasChangedBack(history, WifiState.Off));
        Assert.False(WifiOperation.WasChangedBack(history, null));
    }
}
