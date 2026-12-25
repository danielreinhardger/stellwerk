using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Running;
using Stellwerk.Home;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Home;

public class AfterStartSwitchTests : TemporaryFolder
{
    const string Resume = "Resume from phone", ShadowPlay = "NVIDIA ShadowPlay helper", HyperV = "Hyper-V virtual machines";

    readonly StartNotes _notes;
    readonly AfterStartSwitch _switch;

    public AfterStartSwitchTests()
    {
        _notes = new(new(Folder)) { Chosen = ["program:CrossDeviceResume", "program:nvsphelper64", "service:vmcompute"] };
        var ui = new SameThread();
        var engine = new Engine(new Journal(In("journal")), [], elevator: null);
        _switch = new(new Worker(engine, new FakeDialog(), new MessageBar(), new ActivityLog(ui), ui), _notes);
    }

    static RunningItem Running(string key) => Sample.Service(key) with { Key = key };

    IEnumerable<(string, bool)> Shown => _switch.Choices.Select(c => (c.Name, c.IsChosen));

    [Fact]
    public void Offers_what_is_chosen_and_what_else_runs()
    {
        _switch.Offer([Running("program:adb"), Running("service:vmcompute"), Sample.Program("unknown")]);
        Assert.Equal([(Resume, true), (ShadowPlay, true), (HyperV, true), ("Android Debug Bridge", false)], Shown);
        Assert.Equal("What to close (3)", _switch.ChoicesTitle);

        _switch.Offer([]);
        Assert.Equal(4, _switch.Choices.Count);         // nothing leaves the list under the pointer
    }

    [Fact]
    public void A_click_is_saved_at_once()
    {
        _switch.Offer([Running("program:adb")]);
        _switch.Choices[0].IsChosen = false;
        _switch.Choices[3].IsChosen = true;
        Assert.Equal(["program:adb", "program:nvsphelper64", "service:vmcompute"], _notes.Chosen.Order());
        _switch.Choices[1].IsChosen = false;
        Assert.Equal("What to close (2)", _switch.ChoicesTitle);
    }

    [Fact]
    public void Says_what_it_did_last()
    {
        const string always = "Shortly after you sign in, unless something uses them.";
        var time = DateTime.Today.AddHours(8);
        Assert.Equal($"{always} You choose below what to close.", AfterStartSwitch.Describe(false, false, new(time, [])));
        Assert.Equal($"{always} There was no start since you turned it on.", AfterStartSwitch.Describe(true, true, null));
        Assert.Equal($"{always} Last: {Format.When(time)}, nothing had to be closed.",
            AfterStartSwitch.Describe(true, true, new(time, [])));
        Assert.Equal($"{always} Nothing is chosen yet, so choose below what to close.", AfterStartSwitch.Describe(true, false, null));
        Assert.Equal($"{always} Last: {Format.When(time)}, closed {Resume}, {HyperV}.",
            AfterStartSwitch.Describe(true, true, new(time, ["program:CrossDeviceResume", "service:vmcompute", "service:gone"])));
    }
}
