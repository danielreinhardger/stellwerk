using System.Diagnostics;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Pc;

public class LoadedModulesTests
{
    const string Network = "IPHLPAPI.DLL", Unrelated = "no-such.dll";

    [Theory]
    [InlineData(Environment.SpecialFolder.System, "System32")]
    [InlineData(Environment.SpecialFolder.SystemX86, "SysWOW64")]
    public void Sees_the_dlls_of_64_bit_and_32_bit_programs(Environment.SpecialFolder folder, string loadedFrom)
    {
        using var ping = StartedProgram.Ping(folder);
        var modules = new LoadedModules([Network.ToLowerInvariant(), Unrelated]);
        Assert.True(StartedProgram.Soon(() => modules.Of(ping.Entry)?.Count > 0));
        Assert.Equal([Network], modules.Of(ping.Entry)!, StringComparer.OrdinalIgnoreCase);
        Assert.Same(modules.Of(ping.Entry), modules.Of(ping.Entry));        // nothing new, so nothing is made anew
        ping.Process.Refresh();
        Assert.Contains(ping.Process.Modules.Cast<ProcessModule>(),
            m => m.FileName.Contains(loadedFrom, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Not_being_able_to_look_is_something_else_than_finding_nothing()
    {
        ProcessEntry entry;
        using (var ping = StartedProgram.Ping()) entry = ping.Entry;
        Assert.Null(new LoadedModules([Network]).Of(entry));
    }
}
