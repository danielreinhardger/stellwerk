using System.ComponentModel;
using System.Diagnostics;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <param name="Problem">Why it still runs, or null when it was stopped.</param>
public sealed record StopResult(RunningItem Item, string? Problem);

/// <summary>Stops services through the elevated helper, for when the task is missing or does not answer. Windows then asks.</summary>
public sealed class StopWithApproval(Engine engine, IRunObserver observer)
{
    public async Task<IReadOnlyList<StopResult>> StopAsync(IReadOnlyList<RunningItem> services)
    {
        var set = new ChangeSet
        {
            Journaled = false,
            Title = "Stop services",
            Items = [.. services.Select(i => StopServiceOperation.Plan(i.Service!, i.Name))],
        };
        await engine.ApplyAsync(set, observer);
        return [.. services.Zip(set.Items, (item, step) => new StopResult(item, ProblemOf(step)))];
    }

    static string? ProblemOf(ChangeItem step) => step.Status == ItemStatus.Done ? null : step.Message ?? "Not stopped.";
}

/// <summary>Stops services and programs in the way that suits each of them.</summary>
/// <param name="approval">
/// Asks for administrator rights when a service cannot be stopped otherwise. Null = never ask, for when nobody may be there to answer.
/// </param>
public sealed class Stopper(StopWithApproval? approval = null)
{
    static readonly TimeSpan PatienceForGoodbye = TimeSpan.FromSeconds(3), BetweenLooks = TimeSpan.FromMilliseconds(150);

    /// <param name="done">
    /// Hears about each one as soon as it is clear what became of it. Several services take seconds, because one waits for another.
    /// </param>
    public async Task<IReadOnlyList<StopResult>> StopAsync(IReadOnlyCollection<RunningItem> items, Action<StopResult>? done = null)
    {
        var results = new List<StopResult>();
        await Task.WhenAll([StopServicesAsync([.. items.Where(i => i.IsService)], Add),
            .. items.Where(i => !i.IsService).Select(StopProgramAsync)]);
        return results;

        async Task StopProgramAsync(RunningItem item) => Add(await Task.Run(() => TryStopProgram(item)));

        void Add(StopResult result)
        {
            lock (results) results.Add(result);     // without a window, programs end on several threads
            done?.Invoke(result);
        }
    }

    async Task StopServicesAsync(IReadOnlyList<RunningItem> items, Action<StopResult> done)
    {
        if (items.Count == 0) return;
        var waiting = items.ToDictionary(i => i.Service!);
        if (await Task.Run(() => StopRequest.IsAvailable))
        {
            await StopRequest.StopAsync([.. waiting.Keys], (service, problem) =>
            {
                waiting.Remove(service, out var item);
                done(new(item!, problem));
            });
        }
        if (waiting.Count == 0) return;
        var rest = approval is null
            ? waiting.Values.Select(i => new StopResult(i, "Stopping it needs approval."))
            : await approval.StopAsync([.. waiting.Values]);
        foreach (var result in rest) done(result);
    }

    static StopResult TryStopProgram(RunningItem item)
    {
        try
        {
            StopProgram(item);
            return new(item, null);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { return new(item, e.Message); }
    }

    /// <summary>Ends every process of the item that is still the same one we looked at.</summary>
    public static void StopProgram(RunningItem item)
    {
        if (item.IsService) throw new ArgumentException("Services are stopped through Windows.");
        if (item.Rule?.Quit is { } goodbye) AskToQuit(item, goodbye);
        foreach (var process in StillRunning(item)) Kill(process.Pid);
        if (StillRunning(item).Count > 0) throw new InvalidOperationException("It is still running.");
    }

    static void AskToQuit(RunningItem item, string arguments)
    {
        try
        {
            var message = new ProcessStartInfo(item.File!, arguments) { CreateNoWindow = true, UseShellExecute = false };
            using var messenger = Process.Start(message);
            messenger?.WaitForExit(5000);
        }
        catch (Win32Exception) { return; }      // then it is ended the hard way
        for (var waited = TimeSpan.Zero; waited < PatienceForGoodbye && StillRunning(item).Count > 0; waited += BetweenLooks)
            Thread.Sleep(BetweenLooks);
    }

    static void Kill(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            process.Kill();
            process.WaitForExit(3000);
        }
        catch (ArgumentException) { /* ended by itself */ }
    }

    static List<ProcessEntry> StillRunning(RunningItem item)
    {
        var now = ProcessTable.Read();
        return [.. item.Processes.Where(now.Contains)];
    }
}
