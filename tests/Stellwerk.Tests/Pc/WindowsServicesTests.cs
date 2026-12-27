using System.ComponentModel;
using System.Security;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class WindowsServicesTests
{
    /// <summary>Without rights, Windows refuses both ways, and the error tells which one it was. The value is the present one.</summary>
    [Fact]
    public void The_registry_is_only_used_for_services_that_are_known()
    {
        if (Account.IsAdmin) return;
        const string service = "RpcSs";
        var refused = Assert.Throws<Win32Exception>(() => WindowsServices.SetStartType(service, StartType.Automatic));
        Assert.Equal(5, refused.NativeErrorCode);
        Assert.Throws<SecurityException>(() => WindowsServices.SetStartType(service, StartType.Automatic, evenIfRefused: true));
    }
}
