using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>Memory of the whole PC in bytes, counted like Task Manager does.</summary>
public sealed record Memory(long Used, long Total)
{
    public static Memory Read()
    {
        var info = new PerformanceInformation { Size = Marshal.SizeOf<PerformanceInformation>() };
        if (!K32GetPerformanceInfo(ref info, info.Size)) throw new Win32Exception();
        return new((long)(info.PhysicalTotal - info.PhysicalAvailable) * info.PageSize, (long)info.PhysicalTotal * info.PageSize);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceInformation
    {
        public int Size;
        public nint CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache;
        public nint KernelTotal, KernelPaged, KernelNonpaged, PageSize;
        public int Handles, Processes, Threads;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool K32GetPerformanceInfo(ref PerformanceInformation info, int size);
}
