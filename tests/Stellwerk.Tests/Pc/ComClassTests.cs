using System.Runtime.InteropServices;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class ComClassTests
{
    /// <summary>Compiled in advance, .NET leaves these texts out, so Stellwerk adds them. They should read the same.</summary>
    [Theory]
    [InlineData(0x80070002)]        // no such file
    [InlineData(0x80041315)]        // the task scheduler does not run
    [InlineData(0x8024402C)]        // Windows Update found no server, which has no text
    public void Errors_have_the_text_that_dotnet_gives_them(uint code) =>
        Assert.Equal(Marshal.GetExceptionForHR((int)code)!.Message, ComClass.TextOf((int)code));

    [Fact]
    public void A_missing_part_of_Windows_is_named() => Assert.Equal("Some.Part is not available.",
        Assert.Throws<InvalidOperationException>(() => ComClass.Create(Guid.NewGuid(), "Some.Part")).Message);

    /// <summary>These functions are found by their position, so this compares them with what scripts get for the same task.</summary>
    [Fact]
    public void Tasks_are_read_as_scripts_see_them()
    {
        const string onEveryPc = @"\Microsoft\Windows\Defrag\ScheduledDefrag";
        const int owner = 1;
        dynamic theirs = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        theirs.Connect();
        var ours = (ITaskService)ComClass.Create(ITaskService.Kind, "Schedule.Service");
        ours.Connect(null, null, null, null);

        var (expected, task) = (theirs.GetFolder(@"\").GetTask(onEveryPc), ours.GetFolder(@"\").GetTask(onEveryPc));
        Assert.Equal((string)expected.Name, task.GetName());
        Assert.Equal((string)expected.Path, task.GetPath());
        Assert.Equal((int)expected.State, task.GetState());
        Assert.Equal((bool)expected.Enabled, task.GetEnabled());
        Assert.Equal((string)expected.Xml, task.GetXml());
        Assert.Equal("S-1-5-18", ScheduledTask.OwnerIn(task.GetXml()));
        Assert.Equal((string)expected.GetSecurityDescriptor(owner), task.GetSecurityDescriptor(owner));
        Assert.Throws<FileNotFoundException>(() => ours.GetFolder(@"\").GetTask("Nothing of that name"));
    }
}
