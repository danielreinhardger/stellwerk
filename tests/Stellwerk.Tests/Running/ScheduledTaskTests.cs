using System.Xml.Linq;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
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
