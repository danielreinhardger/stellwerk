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

    /// <param name="Seen">All its DLLs by their address, in order.</param>
    /// <param name="Found">Those that are wanted.</param>
    sealed record Known(DateTime Created, nint[] Seen, IReadOnlyDictionary<nint, string> Found)
    {
        public IReadOnlySet<string> Names { get; } = Found.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    readonly HashSet<string> _wanted = wanted.ToHashSet(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, Known> _known = [];
    /// <summary>One for all programs. With one for each, a look at all of them left 2 MB behind.</summary>
    nint[] _room = new nint[1024];
    readonly char[] _path = new char[short.MaxValue];

    /// <summary>Drops what is known about processes that have ended.</summary>
    public void Forget(ProcessTable running)
    {
        foreach (var pid in _known.Keys.Where(pid => running.Find(pid) is null).ToList()) _known.Remove(pid);
    }

    /// <summary>The wanted DLLs that this process has loaded. Null when Windows does not let us look.</summary>
    public IReadOnlySet<string>? Of(ProcessEntry process)
    {
        using var handle = ProcessAccess.Open(process.Pid, ProcessRights.Query | ProcessRights.ReadMemory);
        if (handle is null || CountIn(handle) is not { } count) return null;
        var now = _room.AsSpan(0, count);
        now.Sort();

        var known = _known.GetValueOrDefault(process.Pid);
        if (known?.Created != process.Created) known = null;
        if (known is null || !now.SequenceEqual(known.Seen)) known = _known[process.Pid] = new(process.Created, now.ToArray(), Look());
        return known.Names;

        Dictionary<nint, string> Look()
        {
            var found = new Dictionary<nint, string>();
            foreach (var module in _room.AsSpan(0, count))
            {
                var name = known is not null && Array.BinarySearch(known.Seen, module) >= 0
                    ? known.Found.GetValueOrDefault(module)
                    : WantedAt(handle, module);
                if (name is not null) found[module] = name;
            }
            return found;
        }
    }

    /// <summary>
    /// The name if it is wanted, and null for all others. It asks which file is at that address. K32GetModuleBaseName gives the same
    /// names, but goes through the whole list of the program for each, which took 0.8 seconds for a PC and now takes 0.03.
    /// </summary>
    string? WantedAt(SafeProcessHandle process, nint module)
    {
        var length = K32GetMappedFileNameW(process, module, _path, _path.Length);
        var name = Path.GetFileName(_path.AsSpan(0, length));
        return _wanted.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var wanted) ? wanted : null;
    }

    /// <summary>Puts the addresses of all DLLs of this process into the room. Null when Windows does not tell.</summary>
    int? CountIn(SafeProcessHandle process)
    {
        while (true)
        {
            if (!K32EnumProcessModulesEx(process, _room, _room.Length * nint.Size, out var bytes, All32And64Bit)) return null;
            var count = bytes / nint.Size;
            if (count <= _room.Length) return count;
            _room = new nint[count + 64];       // large programs load thousands
        }
    }

    [DllImport("kernel32.dll")]
    static extern bool K32EnumProcessModulesEx(SafeProcessHandle process, [Out] nint[] modules, int size, out int needed, uint which);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int K32GetMappedFileNameW(SafeProcessHandle process, nint module, [Out] char[] path, int length);
}
