using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>
/// Intel's driver for power and speed (DTT). It is a part of a driver and not a service, so it is found among the devices.
/// Its companion, the Innovation Platform Framework, does not allow anyone to turn it off.
/// </summary>
public static class IntelTuning
{
    public const string Name = "Intel Dynamic Tuning";
    public const string Lose = "Intel's optimization for some games (APO).";
    /// <summary>The same on every PC. Stored in undo records, so it must never change.</summary>
    public const string HardwareId = @"SWC\VID8086_DTT_1.0";
    static readonly Guid SoftwareComponent = new("5c4c3332-344d-483c-8739-259e934c9cc8");

    /// <summary>Null when this PC does not have it.</summary>
    public static IDevice? Find() => Device.Find(SoftwareComponent, HardwareId);
}
