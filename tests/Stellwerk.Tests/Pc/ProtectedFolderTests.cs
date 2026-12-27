using System.Security.AccessControl;
using System.Security.Principal;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class ProtectedFolderTests
{
    const string Administrators = "S-1-5-32-544", Windows = "S-1-5-18", User = "S-1-5-21-1-2-3-1001";

    static Dictionary<string, FileSystemRights> RightsFor(string? reader) =>
        ProtectedFolder.OnlyFor(reader is null ? null : new(reader)).GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>().ToDictionary(rule => rule.IdentityReference.Value, rule => rule.FileSystemRights);

    /// <summary>noid-privacy has to read its scripts as this user. Whoever could change them would get administrator rights.</summary>
    [Fact]
    public void The_reader_can_read_and_nothing_else()
    {
        var rights = RightsFor(User);
        Assert.Equal([Windows, User, Administrators], rights.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize, rights[User]);
    }

    [Fact]
    public void Without_a_reader_only_administrators_and_Windows_get_in() =>
        Assert.Equal([Windows, Administrators], RightsFor(null).Keys.Order(StringComparer.Ordinal));
}
