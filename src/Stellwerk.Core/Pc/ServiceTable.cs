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
}
