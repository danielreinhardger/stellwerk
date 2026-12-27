using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

namespace Stellwerk.Core.Pc;

/// <summary>Installed services: how they are set up, and starting and stopping them.</summary>
public static class WindowsServices
{
    const int OwnProcess = 0x10, SharedProcess = 0x20, PerUser = 0x40, PerUserInstance = 0x80;       // bits of a service's type
    const int AccessDenied = 5;
    const string SharedHost = "svchost.exe";
    static readonly TimeSpan PatienceWhenStopping = TimeSpan.FromSeconds(15);

    /// <summary>One of <see cref="StartType"/>, or null when there is no such service.</summary>
    public static string? StartTypeOf(string service)
    {
        using var key = Open(service);
        return key?.GetValue("Start") switch
        {
            (int)StartType.AutomaticCode => key.GetValue("DelayedAutostart") is 1 ? StartType.AutomaticDelayed : StartType.Automatic,
            (int)StartType.ManualCode => StartType.Manual,
            (int)StartType.DisabledCode => StartType.Disabled,
            _ => null,
        };
    }

    public static string DisplayName(string service)
    {
        if (Instances(service) is [var first, ..]) return first.DisplayName.Split('_')[0];
        using var key = Open(service);
        return Text(key?.GetValue("DisplayName") as string) ?? service;
    }

    /// <summary>What the vendor says the service is for.</summary>
    public static string? Description(string service)
    {
        using var key = Open(service);
        return Text(key?.GetValue("Description") as string);
    }

    /// <summary>The program file of a service, if it exists.</summary>
    public static string? FileOf(string service)
    {
        using var key = Open(service);
        if (key?.GetValue("ImagePath") is not string raw) return null;
        var command = Environment.ExpandEnvironmentVariables(raw).Trim();
        var path = command.StartsWith('"') ? command.Split('"')[1]
            : command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) is > 0 and var dot ? command[..(dot + ".exe".Length)]
            : command;
        return File.Exists(path) ? path : null;
    }

    /// <summary>The program file, unless it is the host that most Windows services share.</summary>
    public static string? OwnFileOf(string service) =>
        FileOf(service) is { } file && !file.EndsWith(SharedHost, StringComparison.OrdinalIgnoreCase) ? file : null;

    public static bool IsRunning(string service) =>
        Instances(service).Any(s => s.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending);

    /// <summary>Drivers sit next to services in the registry, and Windows may not start without one.</summary>
    public static bool IsDriver(string service)
    {
        using var key = Open(service);
        return key?.GetValue("Type") is int type && (type & (OwnProcess | SharedProcess)) == 0;
    }

    /// <summary>The per-user service that belongs to one signed-in user, such as Name_1a2b3c.</summary>
    public static bool IsInstance(string service)
    {
        using var key = Open(service);
        return key?.GetValue("Type") is int type && (type & PerUserInstance) != 0;
    }

    /// <summary>Windows guards it against everyone, administrators included. Virus scanners get this protection.</summary>
    public static bool IsProtected(string service)
    {
        using var key = Open(service);
        return key?.GetValue("LaunchProtected") is int and not 0;
    }

    /// <summary>
    /// Services that cannot run without this one, in an order in which they can be started. Empty when Windows does not tell, which only
    /// happens for services that nobody may stop.
    /// </summary>
    public static List<string> Dependents(string service)
    {
        try { return [.. Instances(service).SelectMany(s => s.DependentServices).Select(s => s.ServiceName).Distinct().Reverse()]; }
        catch (InvalidOperationException) { return []; }
    }

    /// <param name="evenIfRefused">
    /// Some services that come with a Store app let nobody change them, administrators included. The registry still can. Protection
    /// programs refuse as well and mean it, so this is only for services that are known.
    /// </param>
    /// <returns>False when Windows only takes it over at the next restart.</returns>
    internal static bool SetStartType(string service, string type, bool evenIfRefused = false)
    {
        var code = StartType.CodeOf(type);
        // Templates of per-user services reject the service manager. Windows reads them from the registry at sign-in.
        if (IsTemplate(service)) WriteStartCode(service, code);
        else
        {
            try { ServiceManager.SetStart(service, code, delayed: type == StartType.AutomaticDelayed); }
            catch (Win32Exception e) when (evenIfRefused && e.NativeErrorCode == AccessDenied)
            {
                WriteStartCode(service, code);
                return false;
            }
        }
        return true;
    }

    /// <summary>False when it is still running afterwards. One that shares its process is left to the next restart.</summary>
    internal static bool Stop(string service)
    {
        if (ServiceTable.SharesProcess(ServiceTable.Read(), [service, .. Dependents(service)])) return false;
        var stopped = true;
        foreach (var instance in Instances(service).Where(s => s.Status != ServiceControllerStatus.Stopped))
        {
            try
            {
                instance.Stop();
                instance.WaitForStatus(ServiceControllerStatus.Stopped, PatienceWhenStopping);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ServiceProcess.TimeoutException) { stopped = false; }
        }
        return stopped;
    }

    internal static void Start(string service)
    {
        foreach (var instance in Instances(service).Where(s => s.Status == ServiceControllerStatus.Stopped))
        {
            try { instance.Start(); }
            catch (InvalidOperationException) { /* starts by itself when needed */ }
        }
    }

    /// <summary>Per-user services run as Name_1a2b3c, once per user. The template itself never runs.</summary>
    static List<ServiceController> Instances(string service)
    {
        var template = IsTemplate(service);
        return [.. ServiceController.GetServices().Where(s =>
            s.ServiceName.Equals(service, StringComparison.OrdinalIgnoreCase)
            || template && s.ServiceName.StartsWith(service + "_", StringComparison.OrdinalIgnoreCase))];
    }

    static bool IsTemplate(string service)
    {
        using var key = Open(service);
        return key?.GetValue("Type") is int type && (type & PerUser) != 0 && (type & PerUserInstance) == 0;
    }

    static void WriteStartCode(string service, uint code)
    {
        using var key = Open(service, writable: true) ?? throw new InvalidOperationException("Service not found.");
        key.SetValue("Start", (int)code, RegistryValueKind.DWord);
    }

    /// <summary>
    /// Null also for names that no service can have. The registry ignores a backslash at the end, and Windows everything after a null
    /// character, so both would find a service whose real name was refused.
    /// </summary>
    static RegistryKey? Open(string service, bool writable = false) => service.Any(c => char.IsControl(c) || c is '\\' or '/')
        ? null
        : Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{service}", writable);

    /// <summary>Looks up texts that are stored as "@file.dll,-123".</summary>
    static string? Text(string? raw)
    {
        if (raw?.StartsWith('@') != true) return raw;
        var text = new char[2048];
        return SHLoadIndirectString(raw, text, text.Length, 0) == 0 ? new string(text).Split('\0')[0] : null;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int SHLoadIndirectString(string source, [Out] char[] text, int length, nint reserved);
}
