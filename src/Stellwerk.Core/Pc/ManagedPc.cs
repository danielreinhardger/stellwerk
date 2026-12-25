using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>Whether a company or school manages this PC. What is good advice at home can break its rules.</summary>
public static class ManagedPc
{
    const int Domain = 3;

    public static bool IsManaged => IsInDomain() || IsUnderDeviceManagement();

    static bool IsInDomain()
    {
        if (NetGetJoinInformation(null, out var name, out var kind) != 0) return false;
        NetApiBufferFree(name);
        return kind == Domain;
    }

    /// <summary>Intune and the like.</summary>
    static bool IsUnderDeviceManagement() => IsDeviceRegisteredWithManagement(out var isManaged, 0, 0) == 0 && isManaged;

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    static extern int NetGetJoinInformation(string? server, out nint name, out int kind);
    [DllImport("netapi32.dll")] static extern int NetApiBufferFree(nint buffer);
    [DllImport("mdmregistration.dll")] static extern int IsDeviceRegisteredWithManagement(out bool isManaged, int length, nint userName);
}
