using System.Runtime.InteropServices;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Apps;

/// <summary>Name without version, and the family name that identifies an app across versions.</summary>
public sealed record StorePackage(string Name, string Family)
{
    /// <summary>
    /// The package a program file belongs to, from its folder name: Name_Version_Architecture__Publisher.
    /// Null for programs that did not come from the Store.
    /// </summary>
    public static StorePackage? OfFile(string path)
    {
        if (AppsFolder(path) is not { Length: > 0 } root) return null;
        var folder = path[root.Length..].Split('\\')[0];
        return folder.Split('_') is [var name, _, .., var publisher] ? new(name, $"{name}_{publisher}") : null;
    }

    static readonly string OnThisDrive = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Folder;
    const string Folder = @"\WindowsApps\";

    /// <summary>
    /// The start of the path, if it is a folder in which only Windows installs apps. Other programs can call a folder the same. On another
    /// drive, it sits right at the top.
    /// </summary>
    static string? AppsFolder(string path) =>
        path.StartsWith(OnThisDrive, StringComparison.OrdinalIgnoreCase) ? OnThisDrive
        : path.Length > 2 && path[1] == ':' && path[0] != OnThisDrive[0]
            && path.AsSpan(2).StartsWith(Folder, StringComparison.OrdinalIgnoreCase) ? path[..(2 + Folder.Length)]
        : null;

    public static string NameOf(string family) => family[..family.LastIndexOf('_')];
}

public sealed record StoreApp(
    string Label, string Family, string Version, AppRule? Rule, string? Publisher, DateTime? Installed, string? Folder);

/// <summary>Apps from the Store, for the user who runs this program.</summary>
public static class StoreApps
{
    /// <summary>What this user could remove. Frameworks and system parts are left out.</summary>
    public static List<StoreApp> Removable()
    {
        var apps = new List<StoreApp>();
        foreach (var package in InstalledPackage.All())
        {
            try
            {
                if (Describe(package) is { } app) apps.Add(app);
            }
            catch (Exception e) when (e is COMException or FileNotFoundException or ArgumentException) { /* half-removed package */ }
        }
        return [.. apps.OrderBy(a => a.Label)];
    }

    static StoreApp? Describe(InstalledPackage package)
    {
        if (package.IsFramework || package.IsResource || package.IsOptional) return null;
        if (package.Signature == PackageSignature.System) return null;
        var rule = AppCatalog.RuleFor(package.Name);
        if (rule is null && AppCatalog.IsProtected(package.Name)) return null;

        var label = rule?.Label ?? package.DisplayName;
        if (string.IsNullOrWhiteSpace(label)) label = package.Name;
        return new(label, package.FamilyName, package.Version, rule, package.Publisher, package.Installed, package.Folder);
    }

    /// <summary>Installed version, or "" when it is not installed.</summary>
    public static string Version(string family) => Main(family).FirstOrDefault()?.Version ?? "";

    public static string? DisplayName(string family)
    {
        try { return Main(family).FirstOrDefault()?.DisplayName; }
        catch (COMException) { return null; }
    }

    internal static void Remove(string family)
    {
        foreach (var package in Main(family).ToList()) package.Remove();
    }

    public static byte[]? Logo(string family, int size) => Main(family).FirstOrDefault()?.ReadLogo(size);

    /// <summary>The app itself, without its language and scaling packages.</summary>
    static IEnumerable<InstalledPackage> Main(string family) => InstalledPackage.OfFamily(family).Where(p => !p.IsResource);

    /// <summary>Space an app takes. Files Windows does not let us see are left out.</summary>
    public static long SizeOf(string? folder)
    {
        if (folder is null || !Directory.Exists(folder)) return 0;
        var everything = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        return new DirectoryInfo(folder).EnumerateFiles("*", everything).Sum(f => f.Length);
    }
}
