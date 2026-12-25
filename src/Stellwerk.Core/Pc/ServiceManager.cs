using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

/// <summary>Closes a connection to the service manager or to one service.</summary>
sealed class ServiceHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
{
    protected override bool ReleaseHandle() => CloseServiceHandle(handle);

    public ServiceHandle OrThrow() => IsInvalid ? throw new Win32Exception() : this;

    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(nint handle);
}

/// <summary>The part of the service manager that ServiceController does not offer, or only with administrator rights.</summary>
static unsafe class ServiceManager
{
    const uint Connect = 1, Enumerate = 4;
    const uint QueryAndChangeConfig = 3;
    const uint NoChange = uint.MaxValue;
    const int DelayedStartInfo = 3;
    const uint Win32Services = 0x30, OnlyRunning = 1;
    const int MoreData = 234, LargestList = 8 << 20;

    public static void SetStart(string service, uint code, bool delayed)
    {
        using var manager = OpenSCManagerW(null, null, Connect).OrThrow();
        using var handle = OpenServiceW(manager, service, QueryAndChangeConfig).OrThrow();
        if (!ChangeServiceConfigW(handle, NoChange, code, NoChange, null, null, 0, null, null, null, null)) throw new Win32Exception();
        if (code != StartType.AutomaticCode) return;
        var on = delayed ? 1 : 0;
        ChangeServiceConfig2W(handle, DelayedStartInfo, ref on);
    }

    public static List<RunningService> Running()
    {
        using var manager = OpenSCManagerW(null, null, Enumerate).OrThrow();
        for (var size = 256 << 10; ; size *= 2)
        {
            var buffer = (byte*)NativeMemory.Alloc((nuint)size);
            try
            {
                var resume = 0;
                if (EnumServicesStatusExW(manager, 0, Win32Services, OnlyRunning, buffer, size, out _, out var count, ref resume, null))
                    return Entries((ServiceStatus*)buffer, count);
                if (Marshal.GetLastPInvokeError() != MoreData || size >= LargestList) throw new Win32Exception();
            }
            finally { NativeMemory.Free(buffer); }
        }
    }

    static List<RunningService> Entries(ServiceStatus* first, int count)
    {
        var list = new List<RunningService>(count);
        for (var s = first; s < first + count; s++)
            list.Add(new(new string(s->Name), new string(s->Display), s->Pid, (s->Accepts & ServiceStatus.Stop) != 0));
        return list;
    }

    /// <summary>ENUM_SERVICE_STATUS_PROCESS on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 56)]
    struct ServiceStatus
    {
        public const int Stop = 1;
        [FieldOffset(0)] public char* Name;
        [FieldOffset(8)] public char* Display;
        [FieldOffset(24)] public int Accepts;
        [FieldOffset(44)] public int Pid;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ServiceHandle OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ServiceHandle OpenServiceW(ServiceHandle manager, string service, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool ChangeServiceConfigW(ServiceHandle service, uint type, uint start, uint error, string? path, string? group,
        nint tag, string? dependencies, string? account, string? password, string? display);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool ChangeServiceConfig2W(ServiceHandle service, uint what, ref int value);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumServicesStatusExW(ServiceHandle manager, int level, uint type, uint state, byte* buffer, int size,
        out int needed, out int count, ref int resume, string? group);
}
