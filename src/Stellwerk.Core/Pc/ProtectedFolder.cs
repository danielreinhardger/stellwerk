using System.Security.AccessControl;
using System.Security.Principal;

namespace Stellwerk.Core.Pc;

/// <summary>
/// A folder for files that are written with administrator rights. Other users of the PC cannot open anything in it. Holding a file open
/// would be enough to stop whoever wants to read, replace or delete it.
/// </summary>
static class ProtectedFolder
{
    /// <summary>Makes the folder, or gives one that is there these rights. Only administrators and Windows can open it.</summary>
    public static void Create(string path) => Create(path, OnlyFor(reader: null));

    /// <summary>The same, but this user may read what is in it. Whoever could before no longer can.</summary>
    /// <param name="user">Null when Windows does not say who that is. Then every user may, or nobody would get an answer.</param>
    public static void CreateFor(string? user, string path) =>
        Create(path, OnlyFor(user is null ? new(WellKnownSidType.BuiltinUsersSid, null) : new(user)));

    static void Create(string path, DirectorySecurity rights)
    {
        var folder = Directory.CreateDirectory(path);
        // Without administrator rights, as in tests, this program could not open it itself any more.
        if (Account.IsAdmin) folder.SetAccessControl(rights);
    }

    internal static DirectorySecurity OnlyFor(SecurityIdentifier? reader)
    {
        var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var rights = new DirectorySecurity();
        rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        rights.SetOwner(administrators);        // an owner could give itself the right to write
        Allow(administrators, FileSystemRights.FullControl);
        Allow(system, FileSystemRights.FullControl);
        if (reader is not null) Allow(reader, FileSystemRights.ReadAndExecute);
        return rights;

        void Allow(SecurityIdentifier who, FileSystemRights what) => rights.AddAccessRule(new(who, what,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
    }
}
