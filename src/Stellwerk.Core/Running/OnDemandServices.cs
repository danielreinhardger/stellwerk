using System.ServiceProcess;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>Services that Windows starts on request and never stops. Stops them when nobody uses them.</summary>
public static class OnDemandServices
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Needs administrator rights, and looks afresh who uses the service. Returns who uses it, or null when it was stopped.
    /// Refuses everything that is not on the list, because the name can come from any program.
    /// </summary>
    public static string? Stop(string service)
    {
        var rule = ServiceCatalog.Default.OnDemand.FirstOrDefault(r => r.Name.Equals(service, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"{service} is not on the list of services that can be stopped.");
        if (ServiceTable.Read().Find(s => s.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase)) is not { } running) return null;

        using var controller = new ServiceController(rule.Name);
        var needsIt = controller.DependentServices.FirstOrDefault(d => d.Status != ServiceControllerStatus.Stopped);
        if (needsIt is not null) return needsIt.DisplayName;
        if (ServiceUsers.Of(new(rule.Name, rule.Idle!, running.Pid)) is { } user) return user.Name;

        controller.Stop(stopDependentServices: false);
        try { controller.WaitForStatus(ServiceControllerStatus.Stopped, Patience); }
        catch (System.ServiceProcess.TimeoutException)
        {
            throw new InvalidOperationException($"It did not stop within {Patience.TotalSeconds:0} seconds.");
        }
        return null;
    }
}
