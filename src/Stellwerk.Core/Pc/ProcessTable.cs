namespace Stellwerk.Core.Pc;

/// <summary>
/// One process as Windows counts it. Memory = private working set, the number Task Manager shows.
/// Switches = how often its threads got to run, which is what keeps waking a CPU that has nothing to do.
/// </summary>
public sealed record ProcessEntry(
    int Pid, int Parent, string Name, DateTime Created, long CpuMs, long Memory, long IoBytes, int Session, long Switches = 0,
    int Threads = 0, int Handles = 0)
{
    /// <summary>The name without ".exe".</summary>
    public string Program => Path.GetFileNameWithoutExtension(Name);

    /// <summary>Whether this is its name without ".exe". Asked thousands of times per look, so it makes no text of its own.</summary>
    public bool Is(string program) =>
        Path.GetFileNameWithoutExtension(Name.AsSpan()).Equals(program, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when both are the same process, maybe at different moments.</summary>
    public bool Is(ProcessEntry other) => Pid == other.Pid && Created == other.Created;
}

/// <summary>
/// All processes at one moment. Windows gives the id of a process that ended to a new one, so ids alone never tell
/// whether two entries belong together. Every question about that is answered here.
/// </summary>
public sealed class ProcessTable(IEnumerable<ProcessEntry> entries)
{
    const int LongestFamily = 32;

    readonly Dictionary<int, ProcessEntry> _byPid = entries.ToDictionary(p => p.Pid);

    public static ProcessTable Read() => new(ProcessReader.Read());

    public IReadOnlyCollection<ProcessEntry> All => _byPid.Values;

    public ProcessEntry? Find(int pid) => _byPid.GetValueOrDefault(pid);

    /// <summary>The process that asks.</summary>
    public ProcessEntry Me => _byPid[Environment.ProcessId];

    /// <summary>True when this very process still runs, and not a younger one with its id.</summary>
    public bool Contains(ProcessEntry process) => Find(process.Pid)?.Is(process) == true;

    /// <summary>The process that started this one, or null when it has ended.</summary>
    public ProcessEntry? ParentOf(ProcessEntry process) =>
        Find(process.Parent) is { } parent && parent.Pid != process.Pid && parent.Created <= process.Created ? parent : null;

    /// <summary>The process itself, then the one that started it, and so on.</summary>
    public IEnumerable<ProcessEntry> WithAncestors(ProcessEntry process)
    {
        var next = process;
        for (var depth = 0; depth <= LongestFamily && next is not null; depth++)
        {
            yield return next;
            next = ParentOf(next);
        }
    }

    /// <summary>True for a process and for everything it started.</summary>
    public bool IsPartOf(ProcessEntry process, int pid) => WithAncestors(process).Any(p => p.Pid == pid);
}
