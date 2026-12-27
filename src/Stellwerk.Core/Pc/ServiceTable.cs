namespace Stellwerk.Core.Pc;

public sealed record RunningService(string Name, string Display, int Pid, bool CanStop)
{
    /// <summary>Per-user services run as Name_1a2b3c.</summary>
    public bool Is(string service) =>
        Name.Equals(service, StringComparison.OrdinalIgnoreCase)
        || Name.StartsWith(service + "_", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Running services with their process, readable without administrator rights.</summary>
public static class ServiceTable
{
    public static List<RunningService> Read() => ServiceManager.Running();

    /// <summary>
    /// Whether another service runs in the same process. On PCs where Windows saves memory that way, a dozen do. An error while one of
    /// them stops takes all of them down, User Manager and the task scheduler included, and stopping one frees next to nothing.
    /// </summary>
    /// <param name="together">What stops along with it does not count as another one.</param>
    public static bool SharesProcess(IReadOnlyCollection<RunningService> running, params string[] together)
    {
        var stopping = running.Where(s => together.Any(s.Is)).ToList();
        return running.Except(stopping).Any(other => stopping.Exists(s => s.Pid == other.Pid));
    }
}
