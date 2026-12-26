using System.Xml.Linq;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

/// <summary>Both tasks run as SYSTEM, so nobody but an administrator may decide what they start.</summary>
public class ScheduledTaskTests
{
    const string Installed = @"C:\Program Files\A & B\s.exe";

    static string Element(string xml, string name) => XDocument.Parse(xml).Descendants().Single(e => e.Name.LocalName == name).Value;

    [Fact]
    public void Automatic_stopping_looks_every_five_minutes()
    {
        var xml = AutoStop.TaskXml(Installed);
        Assert.Equal((Installed, "--stop-idle"), (Element(xml, "Command"), Element(xml, "Arguments")));
        Assert.Equal(("PT5M", "IgnoreNew"), (Element(xml, "Interval"), Element(xml, "MultipleInstancesPolicy")));
        Assert.Equal(("S-1-5-18", "HighestAvailable"), (Element(xml, "UserId"), Element(xml, "RunLevel")));
        Assert.Contains("after 10 minutes without use", Element(xml, "Description"));
    }

    [Fact]
    public void Stopping_on_request_has_no_schedule()
    {
        var xml = StopRequest.TaskXml(Installed);
        Assert.Equal((Installed, "--stop-now $(Arg0)"), (Element(xml, "Command"), Element(xml, "Arguments")));
        Assert.Equal(("", "Queue"), (Element(xml, "Triggers"), Element(xml, "MultipleInstancesPolicy")));
        Assert.DoesNotContain("Trigger>", xml);
    }

    /// <summary>There is only one task for closing after each start, so it must be clear whose it is before it is replaced.</summary>
    [Fact]
    public void A_task_knows_whom_it_runs_for()
    {
        const string me = "S-1-5-21-1-2-3-1001";
        Assert.Equal(me, ScheduledTask.OwnerIn(AfterStart.TaskXml(Installed, me)));
        Assert.Equal("S-1-5-18", ScheduledTask.OwnerIn(AutoStop.TaskXml(Installed)));
        Assert.False(AfterStart.IsOnFor(me));
    }

    /// <summary>Whoever may see a task can read this, and the text is taken apart without a library for XML.</summary>
    [Theory]
    [InlineData("<Triggers><LogonTrigger><UserId>S-1</UserId></LogonTrigger></Triggers><Principals><Principal id=\"A\"/></Principals>")]
    [InlineData("<Principals>\r\n<Principal id=\"A\"><GroupId>S-1</GroupId></Principal></Principals><Data><UserId>S-2</UserId></Data>")]
    [InlineData("<Description>&lt;Principals&gt;</Description>")]
    [InlineData("")]
    public void A_task_without_a_user_has_no_owner(string xml) => Assert.Null(ScheduledTask.OwnerIn(xml));

    /// <summary>Another user could add a task of that name, and Stellwerk would believe that this user has it on.</summary>
    [Theory]
    [InlineData("O:BA", true)]
    [InlineData("O:SYG:SY", true)]
    [InlineData("O:S-1-5-21-1-2-3-1001", false)]
    [InlineData("O:BU", false)]
    public void Only_tasks_from_an_administrator_count(string owner, bool counts) =>
        Assert.Equal(counts, ScheduledTask.IsFromAdministrator(owner));

    [Theory]
    [InlineData(@"C:\Users\Public\s.exe")]
    [InlineData(@"C:\Program Files\..\Users\Public\s.exe")]
    [InlineData(@"C:\Program Files (x86)\s.exe")]
    public void A_program_others_could_replace_is_refused(string program)
    {
        Assert.Throws<InvalidOperationException>(() => AutoStop.TurnOn(program));
        Assert.Throws<InvalidOperationException>(() => StopRequest.Register(program));
    }

    [Fact]
    public void Turning_it_on_fails_without_the_installed_app()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Assert.False(Environment.ProcessPath!.StartsWith(programFiles, StringComparison.OrdinalIgnoreCase), "Must not run from there.");
        var wasOn = AutoStop.IsOn;
        var item = AutoStopOperation.Plan(on: true);
        new StepRunner(Operations.All).Run(item, Direction.Apply, NoObserver.Instance);
        Assert.Equal(ItemStatus.Failed, item.Status);
        Assert.Equal("This only works with the installed app. Install Stellwerk first.", item.Message);
        Assert.Equal(wasOn, AutoStop.IsOn);
    }
}
