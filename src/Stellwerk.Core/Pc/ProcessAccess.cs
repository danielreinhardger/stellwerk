using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

[Flags]
enum ProcessRights : uint
{
    ReadMemory = 0x0010,
    Query = 0x0400,
    /// <summary>Enough for path and command line, and allowed for most processes.</summary>
    QueryLimited = 0x1000,
}

static class ProcessAccess
{
    /// <summary>Null when the process is protected by Windows or has just ended.</summary>
    public static SafeProcessHandle? Open(int pid, ProcessRights rights)
    {
        var handle = OpenProcess(rights, inherit: false, pid);
        if (!handle.IsInvalid) return handle;
        handle.Dispose();
        return null;
    }

    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(ProcessRights rights, bool inherit, int pid);
}
