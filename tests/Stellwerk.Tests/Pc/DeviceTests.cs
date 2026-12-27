using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

/// <summary>Only reads. Turning a device on or off needs administrator rights.</summary>
public class DeviceTests
{
    static readonly Guid System = new("4d36e97d-e325-11ce-bfc1-08002be10318");

    [Fact]
    public void A_device_that_every_PC_has_is_found_and_works()
    {
        var device = Device.Find(System, @"root\MSSMBIOS");      // in any case, as Windows compares it
        Assert.NotNull(device);
        Assert.Equal((true, true), (device.IsOn, device.IsWorking));
    }

    [Fact]
    public void A_device_this_PC_does_not_have_is_not_found() => Assert.Null(Device.Find(System, @"ROOT\NoSuchDevice"));

    [Fact]
    public void A_kind_of_device_nobody_knows_has_none() => Assert.Null(Device.Find(Guid.NewGuid(), @"ROOT\mssmbios"));
}
