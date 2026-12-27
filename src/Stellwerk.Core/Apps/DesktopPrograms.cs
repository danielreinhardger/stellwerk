using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Stellwerk.Core.Apps;

/// <param name="Icon">A program or icon file, optionally with ",index".</param>
public sealed record DesktopProgram(string Name, string? Publisher, string? Icon, string? Folder, long Bytes, DateTime? Installed);

/// <summary>What Windows Settings knows about desktop programs. winget lists the same names but has no icon, size or date.</summary>
public sealed partial class DesktopPrograms(IReadOnlyList<DesktopProgram> all)
{
    static readonly (RegistryKey Root, string Path)[] Places =
    [
        (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
        (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall"),
    ];

    public IReadOnlyCollection<string> Names { get; } = all.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static DesktopPrograms Read() => new([.. Places.SelectMany(place => Read(place.Root, place.Path))]);

    static IEnumerable<DesktopProgram> Read(RegistryKey root, string path)
    {
        using var list = root.OpenSubKey(path);
        foreach (var name in list?.GetSubKeyNames() ?? [])
        {
            using var entry = list!.OpenSubKey(name);
            if (entry?.GetValue("DisplayName") is string { Length: > 0 } display) yield return Describe(display.Trim(), entry);
        }
    }

    static DesktopProgram Describe(string name, RegistryKey entry)
    {
        return new(name, Text("Publisher"), Text("DisplayIcon"), Text("InstallLocation"),
            Bytes: entry.GetValue("EstimatedSize") is int kilobytes ? kilobytes * 1024L : 0,
            Installed: Day(Text("InstallDate")));

        string? Text(string value) => entry.GetValue(value) is string { Length: > 0 } text ? text.Trim().Trim('"') : null;
        static DateTime? Day(string? text) =>
            DateTime.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }

    /// <summary>
    /// The entry for a name from winget, which shortens long names with "…". One with an icon is preferred. When several programs fit a
    /// shortened name, the answer has just that name: showing one of them could remove another.
    /// </summary>
    public DesktopProgram? Match(string wingetName)
    {
        if (!wingetName.EndsWith('…')) return Best(all.Where(p => p.Name.Equals(wingetName, StringComparison.OrdinalIgnoreCase)));
        var start = wingetName.TrimEnd('…');
        var fitting = all.Where(p => p.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase)).ToList();
        return fitting.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count() > 1
            ? new(wingetName, null, null, null, 0, null)
            : Best(fitting);
    }

    static DesktopProgram? Best(IEnumerable<DesktopProgram> same) => same.OrderByDescending(p => p.Icon is not null).FirstOrDefault();

    /// <summary>
    /// Shared parts that other programs need: removing them breaks things without freeing anything worth having. And Stellwerk itself,
    /// which cannot remove its own running program. Windows Settings can, and asks about changes that are still in force.
    /// </summary>
    public static bool HasToStay(string name, string id) => name == "Stellwerk" || Runtime().IsMatch(name) || Runtime().IsMatch(id);

    const string Runtimes =
        @"Redistributable|Runtime|WebView2|VCRedist|\bVCLibs|\bDirectX\b|GameInput|UI\.Xaml|DesktopAppInstaller|(?<!\w)\.NET\b";
    [GeneratedRegex(Runtimes, RegexOptions.IgnoreCase)] private static partial Regex Runtime();
}
