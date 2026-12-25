using System.Globalization;

namespace Stellwerk.Core.Running;

/// <summary>How long a service has been quiet. It is kept as text between two checks, which run in separate processes.</summary>
public sealed record IdleTimer(int Pid, long CpuMs, DateTime Since)
{
    public static readonly TimeSpan LongEnough = TimeSpan.FromMinutes(10);
    /// <summary>Housekeeping a service may do between two checks and still count as idle.</summary>
    const long QuietMs = 250;

    /// <summary>Use, a restart or real work starts the time again.</summary>
    /// <param name="isInUse">The costly question, so it is only asked right before stopping.</param>
    public static (IdleTimer Next, bool Stop) Check(IdleTimer? last, int pid, long cpuMs, Func<bool> isInUse, DateTime now)
    {
        var restarted = new IdleTimer(pid, cpuMs, now);
        var isQuiet = last is not null && last.Pid == pid && cpuMs - last.CpuMs <= QuietMs && last.Since <= now;
        if (!isQuiet) return (restarted, false);
        if (now - last!.Since < LongEnough) return (last with { CpuMs = cpuMs }, false);
        return isInUse() ? (restarted, false) : (last, true);
    }

    public string Write() => FormattableString.Invariant($"{Pid}|{CpuMs}|{Since:O}");

    /// <summary>Null when there is no text or it makes no sense.</summary>
    public static IdleTimer? Parse(string? text)
    {
        if (text?.Split('|') is not [var pid, var cpu, var since]) return null;
        if (!int.TryParse(pid, out var id) || !long.TryParse(cpu, out var ms)) return null;
        var isTime = DateTime.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time);
        return isTime ? new(id, ms, time) : null;
    }
}
