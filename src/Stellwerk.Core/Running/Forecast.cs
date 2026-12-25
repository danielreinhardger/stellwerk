using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>What the PC runs right now, counted like Task Manager does.</summary>
public sealed record PcLoad(int Processes, int Threads, int Handles, int Services, Memory Memory)
{
    public static PcLoad Of(ProcessTable table, IReadOnlyCollection<RunningService> running, Memory memory) =>
        new(table.All.Count, table.All.Sum(p => p.Threads), table.All.Sum(p => p.Handles), running.Count, memory);
}

/// <summary>
/// What goes away when everything Stellwerk recommends is done. Memory is what only the ended programs hold, so Windows frees at
/// least about that much.
/// </summary>
/// <param name="Stop">How many things have to be stopped for that.</param>
/// <param name="Change">How many services have to be changed.</param>
/// <param name="Remove">How many apps have to be removed.</param>
public sealed record Forecast(int Processes, int Services, long Memory, int Stop, int Change, int Remove)
{
    public static readonly Forecast None = new(0, 0, 0, 0, 0, 0);

    /// <summary>How often per second those programs run for a moment.</summary>
    public double Wakes { get; init; }

    /// <param name="idle">What nobody uses right now.</param>
    /// <param name="open">Recommended service changes that are not made yet.</param>
    /// <param name="unwanted">Processes of installed apps that Stellwerk recommends to remove, by app.</param>
    public static Forecast Of(ProcessTable table, IReadOnlyCollection<RunningService> running, IReadOnlyCollection<RunningItem> idle,
        IEnumerable<ServiceRule> open, ILookup<string, int> unwanted, Func<int, double>? wakes = null)
    {
        var changes = open
            .Select(rule => running.Where(s => s.CanStop && s.Is(rule.Name)).ToList())
            .Where(hits => hits.Count > 0).ToList();
        var stopped = idle.Select(i => i.Service).OfType<string>()
            .Concat(changes.SelectMany(hits => hits).Select(s => s.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var ended = WithoutServices(running, stopped)
            .Concat(idle.Where(i => !i.IsService).SelectMany(i => i.Processes).Select(p => p.Pid))
            .Concat(unwanted.SelectMany(app => app))
            .Distinct().Select(table.Find).OfType<ProcessEntry>().ToList();

        return new(
            Processes: ended.Count,
            Services: running.Count(s => stopped.Contains(s.Name)),
            Memory: ended.Sum(p => p.Memory),
            Stop: idle.Count,
            Change: changes.Count,
            Remove: unwanted.Count)
        {
            Wakes = wakes is null ? 0 : ended.Sum(p => wakes(p.Pid)),
        };
    }

    /// <summary>Services can share one process. It only ends when all of them stop.</summary>
    static IEnumerable<int> WithoutServices(IEnumerable<RunningService> running, IReadOnlySet<string> stopped) =>
        running.Where(s => s.Pid != 0).GroupBy(s => s.Pid)
            .Where(shared => shared.All(s => stopped.Contains(s.Name)))
            .Select(shared => shared.Key);
}
