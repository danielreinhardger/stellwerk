using System.ServiceProcess;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

public sealed record ServiceInfo(string Name, string Display, string Start, bool Running, string? Company = null);

/// <summary>Compares the services of this PC with the list.</summary>
public static class ServiceReport
{
    /// <summary>Null when the service is not installed.</summary>
    public static ServiceInfo? Find(string service)
    {
        if (WindowsServices.StartTypeOf(service) is not { } start) return null;
        var title = ServiceCatalog.Default.RuleFor(service)?.Title ?? WindowsServices.DisplayName(service);
        return new(service, title, start, WindowsServices.IsRunning(service));
    }

    /// <summary>Recommended changes that are not made yet, or that something has set back.</summary>
    public static List<ServiceRule> Open() => [.. ServiceCatalog.Default.Trim.Where(r => r.Recommended && IsOff(r))];

    /// <summary>Services that Stellwerk set and something else has changed since.</summary>
    public static List<ServiceRule> ChangedBack(ChangeHistory history)
    {
        var inForce = history.InForce(ServiceOperation.Id);
        return [.. ServiceCatalog.Default.Trim.Where(r => inForce.GetValueOrDefault(r.Name)?.After == r.Target && IsOff(r))];
    }

    /// <summary>The same as names for a message, with Wi-Fi and Intel Dynamic Tuning among them.</summary>
    public static List<string> NamesChangedBack(ChangeHistory history)
    {
        var names = ChangedBack(history).ConvertAll(r => r.Name);
        if (WifiOperation.WasChangedBack(history, WifiState.Read())) names.Add("Wi-Fi");
        if (IntelTuningOperation.TurnedOffHere(history) && IntelTuning.Find()?.IsOn == true) names.Add(IntelTuning.Name);
        return names;
    }

    static bool IsOff(ServiceRule rule) => WindowsServices.StartTypeOf(rule.Name) is { } now && !rule.IsMetBy(now);

    /// <summary>Services of other vendors that start with Windows and that the list does not cover.</summary>
    public static List<ServiceInfo> OtherVendors()
    {
        var found = new List<ServiceInfo>();
        foreach (var service in ServiceController.GetServices())
        {
            var name = service.ServiceName;
            if (WindowsServices.StartTypeOf(name) is not { } start || !StartType.IsAutomatic(start)) continue;
            if (!IsOtherVendors(name, out var company)) continue;
            found.Add(new(name, service.DisplayName, start, service.Status == ServiceControllerStatus.Running, company));
        }
        return found;
    }

    /// <summary>Whether a service that is not on the list may be offered. The elevated helper asks this again.</summary>
    /// <param name="company">Who made it, if its program says so.</param>
    public static bool IsOtherVendors(string service, out string? company)
    {
        company = null;
        if (ServiceCatalog.Default.Knows(service) || ServiceCatalog.IsCritical(service)) return false;
        if (WindowsServices.IsProtected(service)) return false;
        if (WindowsServices.FileOf(service) is not { } file) return false;
        company = ProgramFile.Read(file).Company;
        return company?.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) != true;
    }

    /// <summary>Where to find a picture: the choice in the list, or the service's own program.</summary>
    public static string? PictureOf(string service) =>
        ServiceCatalog.Default.RuleFor(service)?.Picture ?? WindowsServices.OwnFileOf(service);
}
