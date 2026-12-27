using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>What people can use instead of a keyboard.</summary>
public static class TouchInput
{
    const int Digitizer = 94, TouchOrPen = 0x0F;        // SM_DIGITIZER, and its bits for built-in and plugged-in screens and pens

    /// <summary>Whether this PC has a touch screen or a pen right now.</summary>
    public static bool IsThere => (GetSystemMetrics(Digitizer) & TouchOrPen) != 0;

    [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
}
