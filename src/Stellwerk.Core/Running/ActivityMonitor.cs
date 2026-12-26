using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>Tells from the difference between two looks what works and what only sits there. Keep one instance.</summary>
public sealed class ActivityMonitor
{
    /// <summary>"Busy" lasts this long, so entries do not jump between lists.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromSeconds(8);
    const int BusyCpuMsPerSecond = 20;          // 2% of one core
    const int BusyBytesPerSecond = 100_000;     // read and written

    sealed record Seen(ProcessEntry Process, DateTime LastBusy, double Wakes);

    Dictionary<int, Seen> _seen = [];
    DateTime _last;

    public void Look(ProcessTable table, DateTime now)
    {
        var seconds = (now - _last).TotalSeconds;
        _seen = table.All.ToDictionary(p => p.Pid, p => Compare(p, seconds, now));
        _last = now;
    }

    Seen Compare(ProcessEntry process, double seconds, DateTime now)
    {
        if (_seen.GetValueOrDefault(process.Pid) is not { } last || last.Process.Created != process.Created || seconds <= 0)
            return new(process, DateTime.MinValue, 0);
        var busy = (process.CpuMs - last.Process.CpuMs) / seconds > BusyCpuMsPerSecond
            || (process.IoBytes - last.Process.IoBytes) / seconds > BusyBytesPerSecond;
        var wakes = Math.Max(0, process.Switches - last.Process.Switches) / seconds;       // a thread that ended takes its count with it
        return new(process, busy ? now : last.LastBusy, wakes);
    }

    public bool IsBusy(ProcessEntry process) => _seen.TryGetValue(process.Pid, out var seen) && _last - seen.LastBusy < Settle;

    /// <summary>False for one that has only started since the last look, so nobody can say what it does.</summary>
    public bool Knows(ProcessEntry process) => _seen.TryGetValue(process.Pid, out var seen) && seen.Process.Is(process);

    /// <summary>How often per second it ran for a moment.</summary>
    public double WakesOf(int pid) => _seen.GetValueOrDefault(pid)?.Wakes ?? 0;
}
