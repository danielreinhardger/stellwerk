using System.Text.Json.Serialization;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>Signs that a service is in use. Without any, it only counts as used while it works.</summary>
/// <param name="Processes">One of these programs runs.</param>
/// <param name="Modules">Any other process has loaded one of these client DLLs.</param>
/// <param name="Vpn">A VPN is connected.</param>
/// <param name="VirtualMachine">A virtual machine runs.</param>
/// <param name="Sharing">This PC shares its internet connection, for example as a mobile hotspot.</param>
public sealed record IdleRule(string[]? Processes = null, string[]? Modules = null, bool Vpn = false, bool VirtualMachine = false,
    bool Sharing = false);

/// <summary>What Stellwerk recommends for one service.</summary>
/// <param name="Target">The recommended start type.</param>
/// <param name="Lose">What no longer works then.</param>
/// <param name="Recommended">Only for changes that cost hardly anyone anything, on any PC.</param>
/// <param name="Idle">How to tell whether anyone uses it. Null when that cannot be told or it refuses to stop.</param>
/// <param name="For">What it is for.</param>
/// <param name="Back">When it starts again after it was stopped.</param>
/// <param name="Picture">"appx:" plus a package family, or a file with an icon.</param>
/// <param name="Stays">Why it is never stopped, only kept from starting, as a sentence.</param>
public sealed record ServiceRule(string Name, string Target, string Lose, bool Recommended = false, IdleRule? Idle = null,
    string? For = null, string? Back = null, string? Glyph = null, string? Title = null, string? Picture = null,
    string? Stays = null)
{
    /// <summary>A disabled service starts even less often than the list asks for, so it is never set back to manual.</summary>
    public bool IsMetBy(string startType) => startType == Target || startType == StartType.Disabled;
}

/// <summary>A service that looks like a candidate but stays as it is, and why.</summary>
public sealed record KeepRule(string Name, string Why);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ServiceCatalog))]
sealed partial class ServicesJson : JsonSerializerContext;

public sealed record ServiceCatalog(List<ServiceRule> Trim, List<KeepRule> Keep)
{
    public static ServiceCatalog Default { get; } = Json.Resource("services.json", ServicesJson.Default.ServiceCatalog);

    public ServiceRule? RuleFor(string service) => Trim.Find(r => r.Name.Equals(service, StringComparison.OrdinalIgnoreCase));

    /// <summary>Services that Windows starts on request and never stops, and that can be judged.</summary>
    public IEnumerable<ServiceRule> OnDemand => Trim.Where(r => r.Idle is not null);

    public bool Knows(string service) =>
        RuleFor(service) is not null || Keep.Exists(k => k.Name.Equals(service, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Windows does not boot, sign in or stay protected without these. Per-user services run as Name_1a2b3c, once per user.
    /// </summary>
    public static bool IsCritical(string service) =>
        Critical.Contains(service) || service.LastIndexOf('_') is > 0 and var end && Critical.Contains(service[..end]);

    static readonly HashSet<string> Critical = new(StringComparer.OrdinalIgnoreCase)
    {
        // Start and sign-in
        "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "Power", "PlugPlay", "ProfSvc", "UserManager", "Winmgmt", "EventLog",
        "Schedule", "gpsvc", "BrokerInfrastructure", "SystemEventsBroker", "CoreMessagingRegistrar", "StateRepository", "AppXSvc",
        "EventSystem", "SENS", "TextInputManagementService", "DispBrokerDesktopSvc", "camsvc",
        "WpnUserService", "WpnService", "cbdhsvc",
        // Passwords and keys
        "CryptSvc", "KeyIso", "VaultSvc", "NgcSvc", "NgcCtnrSvc",
        // Network
        "Dhcp", "Dnscache", "nsi", "LanmanWorkstation", "WlanSvc", "Netman", "netprofm", "NlaSvc",
        // Protection
        "BFE", "mpssvc", "WinDefend", "MDCoreSvc", "WdNisSvc", "wscsvc", "SecurityHealthService",
        "webthreatdefsvc", "webthreatdefusersvc", "Sense", "BDESVC",
        // Installing and updating
        "TrustedInstaller", "wuauserv", "UsoSvc", "BITS", "msiserver", "sppsvc", "Appinfo",
        // Sound and picture
        "AudioSrv", "AudioEndpointBuilder", "NVDisplay.ContainerLocalSystem",
    };
}
