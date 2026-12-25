using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

/// <summary>
/// Finds out which programs have loaded certain DLLs. Process.Modules reads path, size and version of every DLL, which costs seconds
/// for a whole PC, so this only reads names. It also remembers what it has seen: programs rarely load new DLLs, and only those have
/// to be looked at again. Keep one instance for repeated questions.
/// </summary>
public sealed class LoadedModules(IEnumerable<string> wanted)
{
    const uint All32And64Bit = 3;
    const int LongestName = 260;

    sealed record Known(DateTime Created, HashSet<nint> Seen, Dictionary<nint, string> Found);

    readonly HashSet<string> _wanted = wanted.ToHashSet(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, Known> _known = [];

    /// <summary>Drops what is known about processes that have ended.</summary>
    public void Forget(ProcessTable running)
    {
        foreach (var pid in _known.Keys.Where(pid => running.Find(pid) is null).ToList()) _known.Remove(pid);
    }

    /// <summary>The wanted DLLs that this process has loaded. Empty when Windows does not let us look.</summary>
    public IReadOnlySet<string> Of(ProcessEntry process)
    {
        using var handle = ProcessAccess.Open(process.Pid, ProcessRights.Query | ProcessRights.ReadMemory);
        if (handle is null || Handles(handle) is not { } now) return new HashSet<string>();

        var known = _known.GetValueOrDefault(process.Pid);
        if (known?.Created != process.Created) known = new(process.Created, [], []);
        foreach (var unloaded in known.Found.Keys.Where(module => !now.Contains(module)).ToList()) known.Found.Remove(unloaded);
        foreach (var module in now.Except(known.Seen))
            if (NameOf(handle, module) is { } name && _wanted.Contains(name)) known.Found[module] = name;

        _known[process.Pid] = known with { Seen = now };
        return known.Found.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    static HashSet<nint>? Handles(SafeProcessHandle process)
    {
        var modules = new nint[1024];
        while (true)
        {
            if (!K32EnumProcessModulesEx(process, modules, modules.Length * nint.Size, out var bytes, All32And64Bit)) return null;
            var count = bytes / nint.Size;
            if (count <= modules.Length) return modules.Take(count).ToHashSet();
            modules = new nint[count + 64];     // large programs load thousands
        }
    }

    static string? NameOf(SafeProcessHandle process, nint module)
    {
        var name = new char[LongestName];
        var length = K32GetModuleBaseNameW(process, module, name, name.Length);
        return length > 0 ? new string(name, 0, length) : null;
    }

    [DllImport("kernel32.dll")]
    static extern bool K32EnumProcessModulesEx(SafeProcessHandle process, [Out] nint[] modules, int size, out int needed, uint which);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int K32GetModuleBaseNameW(SafeProcessHandle process, nint module, [Out] char[] name, int length);
}
