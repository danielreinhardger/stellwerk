using System.Net.NetworkInformation;
using Microsoft.Win32;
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

    /// <summary>Per service the program that uses it, or null.</summary>
    public Dictionary<string, User?> Find(IEnumerable<WatchedService> services, ProcessTable table)
    {
        _modules.Forget(table);
        var pass = new Pass(table, ModulesOf, ProcessDetails.PathOf);
        return services.ToDictionary(s => s.Name, Describe, StringComparer.OrdinalIgnoreCase);

        User? Describe(WatchedService service) =>
            pass.Special(service.Rule) is { } special ? new(special, null)
            : pass.UserOf(service) is { } user ? User.Of(user, ProcessDetails.PathOf(user.Pid))
            : null;
    }

    /// <summary>
    /// The name of whoever uses one service right now, or null. This is the question right before stopping it, so a program that hides what
    /// it uses counts as well. It is asked with the rights of Windows, so it opens no file, which another program may have put there.
    /// </summary>
    public static string? NameOf(WatchedService service)
    {
        var pass = new Pass(ProcessTable.Read(), new ServiceUsers([service.Rule]).ModulesOf, ProcessDetails.PathOf);
        return pass.Special(service.Rule) ?? (pass.UserOf(service) ?? pass.HiddenFrom(service))?.Program;
    }

    IReadOnlySet<string>? ModulesOf(ProcessEntry process) =>
        WithoutModules.Contains(process.Pid) ? new HashSet<string>() : _modules.Of(process);

    /// <summary>One look at all programs.</summary>
    /// <param name="modulesOf">Null for a program that does not let itself be looked at.</param>
    internal sealed class Pass(ProcessTable table, Func<ProcessEntry, IReadOnlySet<string>?> modulesOf, Func<int, string?> pathOf)
    {
        const int ServiceSession = 0;       // where services run and nobody signs in
        /// <summary>
        /// Where the programs of Windows are. Defender updates itself in a folder of its own, where only Windows can put anything. Its
        /// helper runs for everyone who signs in, and without this, nothing with a list of DLLs could ever be stopped.
        /// </summary>
        static readonly string[] Windows =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\",
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Microsoft\Windows Defender\Platform\",
        ];

        /// <summary>So that no program is asked twice.</summary>
        readonly Dictionary<int, IReadOnlySet<string>?> _modules = [];

        /// <summary>Several services want to know the same about the network, and each time that takes longer than all the rest.</summary>
        readonly Lazy<bool> _isVpnConnected = new(IsVpnConnected), _isConnectionShared = new(IsConnectionShared);

        /// <summary>A user that is no program, or null.</summary>
        public string? Special(IdleRule rule) =>
            rule.Vpn && _isVpnConnected.Value ? "a connected VPN"
            : rule.VirtualMachine && IsVirtualMachineRunning() ? "a running virtual machine"
            : rule.Sharing && _isConnectionShared.Value ? "a shared internet connection"
            : null;

        public ProcessEntry? UserOf(WatchedService service)
        {
            var (programs, modules) = (service.Rule.Processes ?? [], service.Rule.Modules ?? []);
            return Others(service).FirstOrDefault(p => programs.Any(p.Is))
                ?? (modules.Length == 0 ? null : Others(service).FirstOrDefault(p => Of(p) is { } its && modules.Any(its.Contains)));
        }

        /// <summary>
        /// A program that may use the service and does not let anyone look, as games do that are protected against cheating. Parts of
        /// Windows do it as well, but none of them is a user.
        /// </summary>
        public ProcessEntry? HiddenFrom(WatchedService service) => service.Rule.Modules is null ? null : Others(service)
            .Where(p => p.Session != ServiceSession && Of(p) is null)
            .FirstOrDefault(p => pathOf(p.Pid) is { } path
                && !Windows.Any(folder => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)));

        /// <summary>Helpers that the service started itself do not count as someone using it.</summary>
        IEnumerable<ProcessEntry> Others(WatchedService service) => table.All.Where(p => !table.IsPartOf(p, service.Pid));

        IReadOnlySet<string>? Of(ProcessEntry process) =>
            _modules.TryGetValue(process.Pid, out var known) ? known : _modules[process.Pid] = modulesOf(process);

        /// <summary>Each machine has a worker. The service starts it itself, so it would not count as a user otherwise.</summary>
        bool IsVirtualMachineRunning() => table.All.Any(p => p.Is("vmwp"));

        static bool IsVpnConnected() => NetworkInterface.GetAllNetworkInterfaces()
            .Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Ppp && n.OperationalStatus == OperationalStatus.Up);

        /// <summary>
        /// Whoever shares a connection has this address for the others, also as a mobile hotspot. An administrator can change it.
        /// </summary>
        static bool IsConnectionShared()
        {
            const string settings = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters";
            return HasAddress(Registry.GetValue(settings, "ScopeAddress", null) as string ?? "192.168.137.1");
        }

        internal static bool HasAddress(string address) => NetworkInterface.GetAllNetworkInterfaces()
            .Any(n => n.GetIPProperties().UnicastAddresses.Any(a => a.Address.ToString() == address));
    }
}
