using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Services;

/// <summary>With a device that only exists here, so nothing on this PC changes.</summary>
public class IntelTuningOperationTests
{
    sealed class FakeDevice : IDevice
    {
        public bool IsOn { get; set; } = true;
        public bool IsWorking { get; set; } = true;
        /// <summary>Some drivers only let go at the next restart.</summary>
        public bool HoldsOn { get; init; }

        public void Switch(bool on) => (IsOn, IsWorking) = (on, on || HoldsOn);
    }

    static IntelTuningOperation For(IDevice? device, bool hasBattery = false) => new(() => device, () => hasBattery);

    static ChangeItem Run(IntelTuningOperation operation, bool on)
    {
        var item = IntelTuningOperation.Plan(on);
        operation.Prepare([item]);
        operation.Apply(item, NoObserver.Progress(item));
        item.Status = ItemStatus.Done;
        return item;
    }

    static string Refusal(Action<ChangeItem, StepProgress> way, ChangeItem item) =>
        Assert.Throws<InvalidOperationException>(() => way(item, NoObserver.Progress(item))).Message;

    static ChangeHistory After(params ChangeItem[] items) => new([new ChangeSet { Items = [.. items] }], []);

    [Fact]
    public void A_plan_says_what_it_does_and_needs_approval()
    {
        var item = IntelTuningOperation.Plan(on: false);
        Assert.Equal(("inteltuning", @"SWC\VID8086_DTT_1.0", "off"), (item.Op, item.Target, item.After));
        Assert.Equal("Intel Dynamic Tuning: on → off", item.Label);
        Assert.Equal("Intel Dynamic Tuning: off → on", IntelTuningOperation.Plan(on: true).Label);
        Assert.True(For(null).NeedsAdmin(item));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void It_can_be_turned_both_ways_and_undone(bool on)
    {
        var device = new FakeDevice { IsOn = !on, IsWorking = !on };
        var operation = For(device);
        var item = Run(operation, on);
        Assert.Equal((on, on ? "off" : "on", null), (device.IsOn, item.Before, item.Message));
        operation.Undo(item, NoObserver.Progress(item));
        Assert.Equal(!on, device.IsOn);
    }

    [Fact]
    public void A_driver_that_does_not_let_go_yet_is_told()
    {
        var item = Run(For(new FakeDevice { HoldsOn = true }), on: false);
        Assert.Equal("It is still running. It stays off after the next restart.", item.Message);
    }

    /// <summary>The page checked it before, but any program can write a plan.</summary>
    [Theory]
    [InlineData("off")]
    [InlineData("OFF")]
    [InlineData(null)]
    public void A_PC_with_a_battery_keeps_it(string? after)
    {
        var device = new FakeDevice();
        var item = IntelTuningOperation.Plan(on: false);
        item.After = after;
        Assert.StartsWith("This PC has a battery", Refusal(For(device, hasBattery: true).Apply, item));
        Assert.True(device.IsOn);
    }

    [Fact]
    public void A_battery_is_no_reason_to_leave_it_off_or_to_refuse_an_undo()
    {
        var device = new FakeDevice { IsOn = false, IsWorking = false };
        var operation = For(device, hasBattery: true);
        var item = Run(operation, on: true);
        Assert.True(device.IsOn);
        operation.Undo(item, NoObserver.Progress(item));
        Assert.False(device.IsOn);
    }

    [Theory]
    [InlineData(@"ACPI\PNP0A08")]
    [InlineData("")]
    public void No_other_device_is_ever_touched(string target)
    {
        var device = new FakeDevice();
        var item = IntelTuningOperation.Plan(on: false);
        (item.Target, item.Before) = (target, "off");
        Assert.StartsWith("Stellwerk turns no other device", Refusal(For(device).Apply, item));
        (item.Before, item.After) = ("off", "on");
        Assert.StartsWith("Stellwerk turns no other device", Refusal(For(device).Undo, item));
        Assert.True(device.IsOn);
    }

    [Fact]
    public void A_PC_without_it_says_so() =>
        Assert.Equal("This PC does not have Intel Dynamic Tuning.", Refusal(For(null).Apply, IntelTuningOperation.Plan(on: false)));

    [Fact]
    public void Only_what_Stellwerk_turned_off_counts_as_turned_off_here()
    {
        ChangeItem Done(bool on, ItemStatus status = ItemStatus.Done)
        {
            var item = IntelTuningOperation.Plan(on);
            item.Status = status;
            return item;
        }

        Assert.False(IntelTuningOperation.TurnedOffHere(new([], [])));
        Assert.True(IntelTuningOperation.TurnedOffHere(After(Done(on: false))));
        Assert.False(IntelTuningOperation.TurnedOffHere(After(Done(on: false, ItemStatus.Undone))));
        Assert.False(IntelTuningOperation.TurnedOffHere(After(Done(on: true), Done(on: false))));       // the newest counts
    }
}
