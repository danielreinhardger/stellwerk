using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>What Windows keeps ready for Wi-Fi: a service, and a task that syncs its settings even while the service is off.</summary>
/// <param name="Start">When the service starts.</param>
/// <param name="Syncs">Whether the task may run.</param>
public sealed record WifiState(string Start, bool Syncs)
{
    public const string Service = "WlanSvc";
    public const string Lose = "Wi-Fi, wireless displays and the mobile hotspot.";
    const string WithSync = " + sync task";
    static readonly WindowsTask SyncTask = new(@"\Microsoft\Windows\WlanSvc\CDSSync");

    public static WifiState Off { get; } = new(StartType.Disabled, Syncs: false);

    /// <summary>Null when this Windows has no Wi-Fi.</summary>
    public static WifiState? Read() =>
        WindowsServices.StartTypeOf(Service) is { } start ? new(start, SyncTask.IsEnabled == true) : null;

    /// <summary>Stored in undo records, so it must never change.</summary>
    public override string ToString() => Syncs ? Start + WithSync : Start;

    /// <summary>Null when nobody wrote this text here.</summary>
    internal static WifiState? Parse(string? text)
    {
        if (text is null) return null;
        var syncs = text.EndsWith(WithSync, StringComparison.Ordinal);
        var start = syncs ? text[..^WithSync.Length] : text;
        var isKnown = StartType.IsAutomatic(start) || start is StartType.Manual or StartType.Disabled;
        return isKnown ? new(start, syncs) : null;
    }

    /// <summary>Needs administrator rights.</summary>
    internal void Set()
    {
        WindowsServices.SetStartType(Service, Start);
        if (SyncTask.IsEnabled is { } now && now != Syncs) SyncTask.Switch(Syncs);
    }
}
