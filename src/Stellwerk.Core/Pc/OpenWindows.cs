using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

public static class OpenWindows
{
    /// <summary>Ids of processes with a titled window, on any desktop. Those are open programs, not background leftovers.</summary>
    public static HashSet<int> Owners()
    {
        var owners = new HashSet<int>();
        EnumWindows((window, argument) =>
        {
            if (IsWindowVisible(window) && GetWindowTextLengthW(window) > 0)
            {
                _ = GetWindowThreadProcessId(window, out var pid);
                owners.Add(pid);
            }
            return true;
        }, 0);
        return owners;
    }

    delegate bool OnWindow(nint window, nint argument);
    [DllImport("user32.dll")] static extern bool EnumWindows(OnWindow found, nint argument);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern int GetWindowTextLengthW(nint window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int pid);
}
