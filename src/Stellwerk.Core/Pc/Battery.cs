using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>What tells a laptop from a desktop PC.</summary>
public static class Battery
{
    const byte None = 128;      // BATTERY_FLAG_NO_BATTERY

    public static bool IsThere => !GetSystemPowerStatus(out var status) || IsThereBy(status.Battery);

    /// <summary>When Windows does not know, there may be one.</summary>
    internal static bool IsThereBy(byte flags) => flags == byte.MaxValue || (flags & None) == 0;

    /// <summary>SYSTEM_POWER_STATUS, as far as it matters here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 12)]
    struct PowerStatus
    {
        [FieldOffset(1)] public byte Battery;
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
}
