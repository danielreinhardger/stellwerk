using System.Net.NetworkInformation;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>A running service whose users can be found.</summary>
public sealed record WatchedService(string Name, IdleRule Rule, int Pid);

/// <summary>
/// Finds out who uses services. Reading every program's DLL list is the costly part, so one pass answers for all services, and an
/// instance that is kept only looks at what is new. Use a new one for a fresh look, as before stopping something.
/// </summary>
public sealed class ServiceUsers(IEnumerable<IdleRule> rules)
{
    static readonly int[] WithoutModules = [0, 4, Environment.ProcessId];      // Idle, System and Stellwerk itself

    readonly LoadedModules _modules = new(rules.SelectMany(r => r.Modules ?? []));

    /// <summary>Who uses one service right now, or null.</summary>
    public static User? Of(WatchedService service) => new ServiceUsers([service.Rule]).Find([service], ProcessTable.Read())[service.Name];

    /// <summary>Per service the program that uses it, or null.</summary>
    public Dictionary<string, User?> Find(IEnumerable<WatchedService> services, ProcessTable table)
    {
        _modules.Forget(table);
        var loaded = new Dictionary<int, IReadOnlySet<string>>();      // so that no program is asked twice in one pass
        return services.ToDictionary(s => s.Name, UserOf, StringComparer.OrdinalIgnoreCase);

        User? UserOf(WatchedService service)
        {
            var (programs, modules) = (service.Rule.Processes ?? [], service.Rule.Modules ?? []);
            if (service.Rule.Vpn && IsVpnConnected()) return new("a connected VPN", null);
            if (service.Rule.VirtualMachine && IsVirtualMachineRunning(table)) return new("a running virtual machine", null);
            var user = FirstUser(service, p => programs.Contains(p.Program, StringComparer.OrdinalIgnoreCase));
            if (user is null && modules.Length > 0) user = FirstUser(service, p => modules.Any(ModulesOf(p).Contains));
            return user is null ? null : User.Of(user, ProcessDetails.PathOf(user.Pid));
        }

        // Helpers that the service started itself do not count as someone using it.
        ProcessEntry? FirstUser(WatchedService service, Func<ProcessEntry, bool> uses) =>
            table.All.FirstOrDefault(p => uses(p) && !table.IsPartOf(p, service.Pid));

        IReadOnlySet<string> ModulesOf(ProcessEntry process)
        {
            if (loaded.TryGetValue(process.Pid, out var known)) return known;
            return loaded[process.Pid] = WithoutModules.Contains(process.Pid) ? new HashSet<string>() : _modules.Of(process);
        }
    }

    /// <summary>Each machine has a worker. The service starts it itself, so it would not count as a user otherwise.</summary>
    static bool IsVirtualMachineRunning(ProcessTable table) =>
        table.All.Any(p => p.Program.Equals("vmwp", StringComparison.OrdinalIgnoreCase));

    static bool IsVpnConnected() => NetworkInterface.GetAllNetworkInterfaces()
        .Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Ppp && n.OperationalStatus == OperationalStatus.Up);
}
