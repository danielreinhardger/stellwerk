namespace Stellwerk.Core.Pc;

/// <summary>When Windows starts a service. The words are stored in undo records and shown to the user.</summary>
public static class StartType
{
    public const string Automatic = "Automatic", AutomaticDelayed = "Automatic (delayed)", Manual = "Manual", Disabled = "Disabled";

    internal const uint AutomaticCode = 2, ManualCode = 3, DisabledCode = 4;

    public static bool IsAutomatic(string type) => type is Automatic or AutomaticDelayed;

    internal static uint CodeOf(string type) => type switch
    {
        Automatic or AutomaticDelayed => AutomaticCode,
        Manual => ManualCode,
        Disabled => DisabledCode,
        _ => throw new ArgumentException($"Unknown start type {type}"),
    };
}
