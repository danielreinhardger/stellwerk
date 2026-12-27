using System.Diagnostics;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;

namespace Stellwerk.Tests.Running;

/// <summary>Whatever runs on this PC right now, some things always hold.</summary>
public class RunningScannerTests
{
    static Scan LookTwice()
    {
        var scanner = new RunningScanner();
        scanner.Look(deep: false);      // activity is the difference between two looks
        return scanner.Look(deep: false);
    }

    [Fact]
    public void Never_offers_the_program_itself_or_parts_of_windows()
    {
        var items = LookTwice().Items;
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\";
        Assert.DoesNotContain(items, i => i.Processes.Any(p => p.Pid == Environment.ProcessId));
        Assert.All(items.Where(i => i.State == RunState.Unknown),
            i => Assert.False(i.File!.StartsWith(windows, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct().Count());
        Assert.Equal(items.OrderByDescending(i => i.Memory).Select(i => i.Memory), items.Select(i => i.Memory));
    }

    [Fact]
    public void Says_how_many_services_share_a_process()
    {
        var items = LookTwice().Items.Where(i => i.IsService);
        var running = ServiceTable.Read().ToLookup(s => s.Pid);
        Assert.All(items.Where(i => running.Contains(i.Processes[0].Pid)),
            i => Assert.InRange(i.SharedWith, 0, running[i.Processes[0].Pid].Count() + 2));       // some come and go meanwhile
    }

    /// <summary>Once, eleven services of Windows went down together right after Stellwerk had stopped others.</summary>
    [Fact]
    public void Never_offers_a_service_that_shares_its_process()
    {
        var shared = LookTwice().Items.Where(i => i.SharedWith > 0);
        Assert.All(shared, i => Assert.Contains(i.State, new[] { RunState.InUse, RunState.Fixed }));
    }

    [Fact]
    public void Counts_like_task_manager()
    {
        const int comeAndGo = 15;
        var before = CountProcesses();
        var load = LookTwice().Load;
        var after = CountProcesses();
        Assert.InRange(load.Processes, Math.Min(before, after) - comeAndGo, Math.Max(before, after) + comeAndGo);
        Assert.InRange(load.Services, 30, 500);
        Assert.InRange(load.Threads, load.Processes, 100 * load.Processes);
        Assert.InRange(load.Handles, load.Threads, 2000 * load.Processes);
        Assert.InRange(load.Memory.Used, 1, load.Memory.Total);
    }

    static int CountProcesses() => Process.GetProcesses().Length;
}
