using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Stellwerk.Core.Pc;

/// <summary>Who runs this program, for whom, and with which rights.</summary>
public static partial class Account
{
    const int ElevationType = 18, Approved = 2;     // TokenElevationType, TokenElevationTypeFull
    const int CurrentSession = -1, UserName = 5, DomainName = 7;

    /// <summary>The id of the user who runs this program.</summary>
    public static string Me
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User!.Value;
        }
    }

    public static bool IsAdmin
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>
    /// True when this program has more rights than what the user normally starts: after an approval, or as Windows itself. False for
    /// people who always have administrator rights because Windows never asks them.
    /// </summary>
    public static bool HasExtraRights
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (identity.IsSystem) return true;
            if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) return false;
            // Administrator protection approves with a separate account.
            return KindOf(identity) == Approved || SignedIn is { } user && user != identity.User!.Value;
        }
    }

    static int KindOf(WindowsIdentity identity) =>
        GetTokenInformation(identity.Token, ElevationType, out var kind, sizeof(int), out _) ? kind : throw new Win32Exception();

    /// <summary>
    /// The user in front of the screen, whichever account this program runs under. Windows says it, so no other program can lie about it.
    /// Null when nobody is signed in to this session, or Windows does not know an id for the name.
    /// </summary>
    public static string? SignedIn
    {
        get
        {
            if (Ask(UserName) is not { Length: > 0 } name) return null;
            try { return new NTAccount(Ask(DomainName) ?? "", name).Translate(typeof(SecurityIdentifier)).Value; }
            catch (IdentityNotMappedException) { return null; }
        }
    }

    static string? Ask(int what)
    {
        if (!WTSQuerySessionInformationW(0, CurrentSession, what, out var answer, out _)) return null;
        try { return Marshal.PtrToStringUni(answer); }
        finally { WTSFreeMemory(answer); }
    }

    /// <summary>
    /// Refuses to change things of another user of this PC. Whose settings are meant comes from a plan or an undo record, and those are
    /// files that any program can write.
    /// </summary>
    /// <param name="userId">Throws when it is no user id at all.</param>
    /// <returns>The id as Windows writes it.</returns>
    public static string MustBeMine(string userId)
    {
        var wanted = new SecurityIdentifier(userId).Value;
        // With an approval, this program can run as the administrator who gave it, whose things are nobody's business either.
        var mine = (HasExtraRights ? SignedIn : null) ?? Me;
        return wanted == mine ? wanted : throw new InvalidOperationException("This belongs to another user of this PC.");
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(nint token, int what, out int value, int size, out int needed);
    [LibraryImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSQuerySessionInformationW(nint server, int session, int what, out nint answer, out int bytes);
    [LibraryImport("wtsapi32.dll")] private static partial void WTSFreeMemory(nint memory);
}
