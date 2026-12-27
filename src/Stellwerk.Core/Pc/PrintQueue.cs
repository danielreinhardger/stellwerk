using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>The documents that wait for a printer.</summary>
public static class PrintQueue
{
    const int LocalAndConnected = 2 | 4, WithJobs = 2;      // two flags of EnumPrinters, and the level of detail

    /// <summary>
    /// Whether a printer still has something to do. Documents for a printer that is offline do not count: Windows keeps them, however long
    /// that takes. Sees the network printers of whoever runs this. False when printing is off.
    /// </summary>
    public static bool IsBusy() => Printers().Any(IsBusy);

    internal static bool IsBusy(Printer printer) => printer.Jobs > 0 && (printer.Attributes & Printer.Offline) == 0;

    static Printer[] Printers()
    {
        EnumPrinters(LocalAndConnected, null, WithJobs, null, 0, out var size, out _);
        var buffer = new byte[size];
        if (size == 0 || !EnumPrinters(LocalAndConnected, null, WithJobs, buffer, size, out _, out var count)) return [];
        return MemoryMarshal.Cast<byte, Printer>(buffer)[..count].ToArray();
    }

    /// <summary>PRINTER_INFO_2, as far as it matters here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 136)]
    internal struct Printer
    {
        public const int Offline = 0x400;
        [FieldOffset(104)] public int Attributes;
        [FieldOffset(128)] public int Jobs;
    }

    [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumPrinters(int flags, string? name, int level, [Out] byte[]? buffer, int size, out int needed, out int count);
}
