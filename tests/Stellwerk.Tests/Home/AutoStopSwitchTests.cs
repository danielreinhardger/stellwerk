using Stellwerk.Core.Changes;
using Stellwerk.Core.Running;
using Stellwerk.Home;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Home;

public class AutoStopSwitchTests
{
    /// <summary>Takes the place of the real one, so the tests never touch the scheduled task.</summary>
    sealed class FakeAutoStop : Operation
    {
        public List<string> Asked { get; } = [];
        public override string Name => AutoStopOperation.Id;
        public override bool NeedsAdmin(ChangeItem item) => false;
        public override string? Read(ChangeItem item) => null;
        public override void Apply(ChangeItem item, StepProgress progress) => Asked.Add(item.After!);
        public override void Undo(ChangeItem item, StepProgress progress) { }
    }

    [Theory]
    [InlineData(true, "Stop unused services automatically", "on")]
    [InlineData(false, "Turn off automatic stopping", "off")]
    public void A_change_is_named_after_what_it_does(bool on, string title, string after)
    {
        var set = AutoStopSwitch.Plan(on);
        Assert.Equal((title, "Services", true), (set.Title, set.Area, set.Journaled));
        Assert.Equal((AutoStopOperation.Id, after), (Assert.Single(set.Items).Op, set.Items[0].After));
    }

    [Fact]
    public void Off_it_says_what_it_would_do() =>
        Assert.Equal("After 10 minutes without use. Programs on the list above stay up to you.", AutoStopSwitch.Describe(false, null));

    [Fact]
    public void On_it_says_what_it_did_last()
    {
        const string always = "Checks every 5 minutes and stops a service after 10 minutes without use. ";
        var time = new DateTime(2026, 12, 1, 14, 5, 0);
        Assert.Equal(always + "Nothing had to be stopped yet.", AutoStopSwitch.Describe(true, null));
        Assert.Equal($"{always}Last: NoSuchService, {time:t}.", AutoStopSwitch.Describe(true, ("NoSuchService", time)));
    }

    [Fact]
    public async Task Whatever_was_tried_it_shows_what_the_pc_reports()
    {
        var folder = Directory.CreateTempSubdirectory("stellwerk-").FullName;
        var operation = new FakeAutoStop();
        var (ui, messages) = (new SameThread(), new MessageBar());
        var engine = new Engine(new Journal(folder), [operation], elevator: null);
        var worker = new Worker(engine, new FakeDialog(), messages, new ActivityLog(ui), ui);
        var autoStop = new AutoStopSwitch(worker);
        await autoStop.RefreshAsync();
        var real = autoStop.IsOn;
        var changes = 0;
        autoStop.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(autoStop.IsOn) ? 1 : 0;

        autoStop.IsOn = !real;      // only the stand-in hears of it, so the PC stays as it is
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref changes) == 2, TimeSpan.FromSeconds(10)));
        Assert.Equal(real, autoStop.IsOn);
        Assert.Equal([real ? "off" : "on"], operation.Asked);
        Directory.Delete(folder, recursive: true);
    }
}
