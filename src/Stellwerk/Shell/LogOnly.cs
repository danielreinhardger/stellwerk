using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>For runs whose progress shows somewhere else.</summary>
public sealed class LogOnly(ActivityLog log) : IRunObserver
{
    public void Log(string line) => log.Write(line);
    public void OnStep(ChangeItem item, string step) { }
}
