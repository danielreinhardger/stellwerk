using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;

namespace Stellwerk.Core;

/// <summary>Every kind of change Stellwerk can make. The window and the elevated helper have to know the same ones.</summary>
public static class Operations
{
    public static IReadOnlyList<Operation> All { get; } =
    [
        new ServiceOperation(),
        new SettingOperation(),
        new StoreAppOperation(),
        new WingetOperation(),
        new NoidOperation(),
        new AutoStopOperation(),
        new AfterStartOperation(),
        new StopServiceOperation(),
    ];
}
