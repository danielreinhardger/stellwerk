using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Topics;

namespace Stellwerk.Core;

/// <summary>Every kind of change Stellwerk can make. The window and the elevated helper have to know the same ones.</summary>
public static class Operations
{
    public static IReadOnlyList<Operation> All { get; } =
    [
        new ServiceOperation(),
        new WifiOperation(),
        new IntelTuningOperation(),
        new PrintOperation(),
        new TaskOperation(),
        new SettingOperation(),
        new StoreAppOperation(),
        new WingetOperation(),
        new NoidOperation(),
        new AutoStopOperation(),
        new AfterStartOperation(),
        new StopServiceOperation(),
    ];

    /// <summary>What an item is about, or its own text when nobody here knows its kind.</summary>
    public static string LabelOf(ChangeItem item) => All.FirstOrDefault(o => o.Name == item.Op)?.LabelOf(item) ?? item.Label;
}
