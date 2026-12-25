using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>Reads all processes in one cheap call that needs no rights on them, unlike Process.TotalProcessorTime.</summary>
static unsafe class ProcessReader
{
    const int SystemProcessInformation = 5;
    const int BufferTooSmall = unchecked((int)0xC0000004);
    const int TicksPerMs = 10_000;

    public static List<ProcessEntry> Read()
    {
        var size = 1 << 20;
        while (true)
        {
            var buffer = (byte*)NativeMemory.Alloc((nuint)size);
            try
            {
                var status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out var needed);
                if (status == BufferTooSmall)
                {
                    size = needed + (64 << 10);     // some room for processes that start in between
                    continue;
                }
                if (status != 0) throw new InvalidOperationException($"Windows did not return the process list (0x{status:X8}).");
                return Entries(buffer);
            }
            finally { NativeMemory.Free(buffer); }
        }
    }

    static List<ProcessEntry> Entries(byte* buffer)
    {
        var list = new List<ProcessEntry>();
        for (var at = buffer; ; at += ((SystemProcess*)at)->NextEntry)
        {
            var process = (SystemProcess*)at;
            list.Add(Entry(process));
            if (process->NextEntry == 0) return list;
        }
    }

    static ProcessEntry Entry(SystemProcess* p) => new(
        Pid: (int)p->Pid,
        Parent: (int)p->Parent,
        Name: p->Name == null ? "Idle" : new string(p->Name, 0, p->NameBytes / sizeof(char)),
        Created: p->Created > 0 ? DateTime.FromFileTime(p->Created) : default,
        CpuMs: (p->UserTime + p->KernelTime) / TicksPerMs,
        Memory: p->PrivateWorkingSet,
        IoBytes: p->BytesRead + p->BytesWritten,
        Session: p->Session,
        Switches: Switches(p),
        Threads: (int)p->Threads,
        Handles: (int)p->Handles);

    static long Switches(SystemProcess* process)
    {
        var threads = (SystemThread*)(process + 1);     // they follow their process
        var sum = 0L;
        for (var n = 0; n < process->Threads; n++) sum += threads[n].ContextSwitches;
        return sum;
    }

    /// <summary>SYSTEM_PROCESS_INFORMATION on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 0x100)]
    struct SystemProcess
    {
        [FieldOffset(0x00)] public uint NextEntry;
        [FieldOffset(0x04)] public uint Threads;
        [FieldOffset(0x08)] public long PrivateWorkingSet;
        [FieldOffset(0x20)] public long Created;
        [FieldOffset(0x28)] public long UserTime;
        [FieldOffset(0x30)] public long KernelTime;
        [FieldOffset(0x38)] public ushort NameBytes;
        [FieldOffset(0x40)] public char* Name;
        [FieldOffset(0x50)] public nint Pid;
        [FieldOffset(0x58)] public nint Parent;
        [FieldOffset(0x60)] public uint Handles;
        [FieldOffset(0x64)] public int Session;
        [FieldOffset(0xE8)] public long BytesRead;
        [FieldOffset(0xF0)] public long BytesWritten;
    }

    /// <summary>SYSTEM_THREAD_INFORMATION.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 0x50)]
    struct SystemThread
    {
        [FieldOffset(0x40)] public uint ContextSwitches;
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, byte* buffer, int size, out int needed);
}
