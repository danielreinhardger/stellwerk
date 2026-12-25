using System.Diagnostics;

namespace Stellwerk.Common;

public static class Launcher
{
    /// <summary>Opens a program, a web page or a page of Windows Settings, as if it was double-clicked.</summary>
    public static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}
