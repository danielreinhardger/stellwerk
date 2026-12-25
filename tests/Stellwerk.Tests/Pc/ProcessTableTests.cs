using System.Diagnostics;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Pc;

public class ProcessTableTests
{
    [Fact]
    public void Agrees_with_windows()
    {
        using var me = Process.GetCurrentProcess();
        var entry = ProcessTable.Read().Me;
        Assert.Equal(me.Id, entry.Pid);
        Assert.Equal(me.ProcessName + ".exe", entry.Name, ignoreCase: true);
        Assert.Equal(me.ProcessName, entry.Program, ignoreCase: true);
        Assert.Equal(me.StartTime, entry.Created, TimeSpan.FromSeconds(1));
        Assert.Equal(me.SessionId, entry.Session);
        Assert.InRange(entry.Memory, 1 << 20, me.WorkingSet64 + (64 << 20));
    }

    [Fact]
    public void Counts_how_often_a_program_gets_to_run()
    {
        var before = ProcessTable.Read().Me.Switches;
        for (var n = 0; n < 20; n++) Thread.Sleep(1);       // each sleep hands the CPU over once
        Assert.InRange(ProcessTable.Read().Me.Switches - before, 20, 100_000);
    }

    [Fact]
    public void Details_agree_with_windows()
    {
        using var me = Process.GetCurrentProcess();
        Assert.Equal(Environment.ProcessPath, ProcessDetails.PathOf(me.Id), ignoreCase: true);
        Assert.Contains(me.ProcessName, ProcessDetails.CommandLineOf(me.Id)!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Environment.CurrentDirectory.TrimEnd('\\'), ProcessDetails.FolderOf(me.Id), ignoreCase: true);
    }

    [Fact]
    public void Helpers_belong_to_the_service_that_started_them()
    {
        const int service = 21;
        var table = new ProcessTable(
        [
            Sample.Process(11, 0, "services.exe", 90),
            Sample.Process(service, 11, "GameInputRedistService.exe", 60),
            Sample.Process(31, service, "GameInputRedistService.exe", 50),
            Sample.Process(41, 31, "helper.exe", 40),
            Sample.Process(51, 11, "game.exe", 30),
            Sample.Process(61, service, "older.exe", 70),       // its parent's id now belongs to a younger program
        ]);
        Assert.Equal([service, 31, 41], table.All.Where(p => table.IsPartOf(p, service)).Select(p => p.Pid).Order());
    }

    [Fact]
    public void A_parent_is_older_than_its_child_and_not_the_child_itself()
    {
        var parent = Sample.Process(11, 0, "parent.exe", 60);
        var child = Sample.Process(21, 11, "child.exe", 50);
        var orphan = Sample.Process(31, 11, "orphan.exe", 70);
        var own = Sample.Process(41, 41, "own.exe");
        var table = new ProcessTable([parent, child, orphan, own]);
        Assert.Same(parent, table.ParentOf(child));
        Assert.Null(table.ParentOf(orphan));
        Assert.Null(table.ParentOf(own));
        Assert.Null(table.ParentOf(parent));
        Assert.Equal([child, parent], table.WithAncestors(child));
    }

    [Fact]
    public void An_id_that_was_given_away_is_another_process()
    {
        var process = Sample.Process(11, 0, "a.exe");
        var table = new ProcessTable([process]);
        Assert.True(table.Contains(process with { CpuMs = 500 }));
        Assert.False(table.Contains(process with { Created = process.Created.AddMinutes(-5) }));
        Assert.False(table.Contains(process with { Pid = 13 }));
    }
}
