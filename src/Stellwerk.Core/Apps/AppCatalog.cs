using System.Text.Json.Serialization;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Apps;

/// <summary>A Store app that many people do not need.</summary>
/// <param name="Recommended">Only for apps that keep nothing of the user and can be brought back.</param>
/// <param name="StoreId">Where to get it back. Null when the Store does not offer it.</param>
public sealed record AppRule(string Package, string Label, string Why, string? StoreId, bool Recommended = false);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<AppRule>))]
sealed partial class AppsJson : JsonSerializerContext;

public static class AppCatalog
{
    public static IReadOnlyList<AppRule> Rules { get; } = Json.Resource("apps.json", AppsJson.Default.ListAppRule);

    public static AppRule? RuleFor(string package) =>
        Rules.FirstOrDefault(r => r.Package.Equals(package, StringComparison.OrdinalIgnoreCase));

    /// <summary>True for packages that look like apps but carry something else that would break without them.</summary>
    public static bool IsProtected(string package) =>
        Protected.Any(start => package.StartsWith(start, StringComparison.OrdinalIgnoreCase))
        || package.EndsWith("Extension", StringComparison.OrdinalIgnoreCase)
        || package.EndsWith("Extensions", StringComparison.OrdinalIgnoreCase);

    static readonly string[] Protected =
    [
        // Store, winget and Windows Security
        "Microsoft.WindowsStore", "Microsoft.StorePurchaseApp", "Microsoft.DesktopAppInstaller", "Microsoft.Winget",
        "Microsoft.SecHealthUI",
        // Runtimes, languages and parts of other programs
        "MicrosoftCorporationII.WinAppRuntime", "Microsoft.WindowsAppRuntime", "Microsoft.LanguageExperiencePack",
        "Microsoft.ApplicationCompatibilityEnhancements", "Microsoft.MicrosoftEdge.Stable", "Microsoft.Office.ActionsServer",
        "Microsoft.OfficePushNotificationUtility", "MicrosoftWindows.Client", "NVIDIACorp.", "aimgr",
        // The console window, and the Xbox parts that games need. From Win11Debloat's "unsafe" list.
        "Microsoft.WindowsTerminal", "Microsoft.Xbox.TCUI", "Microsoft.XboxIdentityProvider",
        "Microsoft.XboxSpeechToTextOverlay", "Microsoft.GamingServices",
    ];
}
