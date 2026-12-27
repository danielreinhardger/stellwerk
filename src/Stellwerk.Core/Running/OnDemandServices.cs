using System.Diagnostics;
using System.ServiceProcess;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>Services that Windows starts on request and never stops. Stops them when nobody uses them and they do no work.</summary>
public sealed class OnDemandServices
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(20), Watching = TimeSpan.FromSeconds(1), Fresh = TimeSpan.FromSeconds(2);

    public const string Shared = "Shares its process with other services, so Stellwerk leaves it alone.";

    ActivityMonitor _activity = new();
    DateTime _watched;

    /// <summary>Several services in a row share one look, as long as it is recent.</summary>
    void Watch()
    {
        if (DateTime.UtcNow - _watched < Fresh) return;
        _activity = new();
        _activity.Look(ProcessTable.Read(), DateTime.UtcNow);
        Thread.Sleep(Watching);
        _activity.Look(ProcessTable.Read(), _watched = DateTime.UtcNow);
    }

    /// <summary>
    /// Needs administrator rights, and looks afresh who uses the service. Returns who uses it, or null when it was stopped.
    /// Refuses everything that is not on the list, because the name can come from any program.
    /// </summary>
    public string? Stop(string service)
    {
        var rule = RuleFor(service);
        if (Running(rule) is null) return null;
        if (ServiceTable.SharesProcess(ServiceTable.Read(), rule.Name)) throw new InvalidOperationException(Shared);
        Watch();
        if (Running(rule) is not { } running) return null;
        if (WindowsServices.StartTypeOf(rule.Name) == StartType.Disabled)
            throw new InvalidOperationException("It is disabled, so it could not start again when something needs it.");

        using var controller = new ServiceController(rule.Name);
        var needsIt = controller.DependentServices.FirstOrDefault(d => d.Status != ServiceControllerStatus.Stopped);
        if (needsIt is not null) return needsIt.DisplayName;
        if (Account.IsAdmin) Process.EnterDebugMode();      // lets it see what the programs of other users have loaded
        if (ServiceUsers.NameOf(new(rule.Name, rule.Idle!, running.Pid)) is { } user) return user;
        if (ProcessTable.Read().Find(running.Pid) is not { } process || !_activity.Knows(process) || _activity.IsBusy(process))
            throw new InvalidOperationException("It is working right now.");

        controller.Stop(stopDependentServices: false);
        try { controller.WaitForStatus(ServiceControllerStatus.Stopped, Patience); }
        catch (System.ServiceProcess.TimeoutException)
        {
            throw new InvalidOperationException($"It did not stop within {Patience.TotalSeconds:0} seconds.");
        }
        return null;
    }

    static RunningService? Running(ServiceRule rule) =>
        ServiceTable.Read().Find(s => s.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase));

    internal static ServiceRule RuleFor(string service) =>
        ServiceCatalog.Default.OnDemand.FirstOrDefault(r => r.Name.Equals(service, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"{service} is not on the list of services that can be stopped.");
}
