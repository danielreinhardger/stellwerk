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

    public async Task<IReadOnlyList<StopResult>> StopAsync(IReadOnlyCollection<RunningItem> items)
    {
        var services = StopServicesAsync([.. items.Where(i => i.IsService)]);
        var programs = Task.WhenAll(items.Where(i => !i.IsService).Select(i => Task.Run(() => TryStopProgram(i))));
        return [.. await services, .. await programs];
    }

    async Task<IReadOnlyList<StopResult>> StopServicesAsync(IReadOnlyList<RunningItem> items)
    {
        if (items.Count == 0) return [];
        var problems = await Task.Run(() => StopRequest.IsAvailable) ? await StopRequest.StopAsync([.. items.Select(i => i.Service!)]) : [];
        var hasAnswer = items.ToLookup(i => problems.ContainsKey(i.Service!));
        List<StopResult> results = [.. hasAnswer[true].Select(i => new StopResult(i, problems[i.Service!]))];
        if (!hasAnswer.Contains(false)) return results;
        if (approval is null) return [.. results, .. hasAnswer[false].Select(i => new StopResult(i, "Stopping it needs approval."))];
        return [.. results, .. await approval.StopAsync([.. hasAnswer[false]])];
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
