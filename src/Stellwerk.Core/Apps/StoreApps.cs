using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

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
        var folders = path.Split('\\');
        var root = Array.FindIndex(folders, f => f.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase));
        if (root < 0 || root + 1 >= folders.Length) return null;
        return folders[root + 1].Split('_') is [var name, _, .., var publisher] ? new(name, $"{name}_{publisher}") : null;
    }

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
        foreach (var package in new PackageManager().FindPackagesForUser(""))
        {
            try
            {
                if (Describe(package) is { } app) apps.Add(app);
            }
            catch (Exception e) when (e is COMException or FileNotFoundException or ArgumentException) { /* half-removed package */ }
        }
        return [.. apps.OrderBy(a => a.Label)];
    }

    static StoreApp? Describe(Package package)
    {
        if (package.IsFramework || package.IsResourcePackage || package.IsOptional) return null;
        if (package.SignatureKind == PackageSignatureKind.System) return null;
        var rule = AppCatalog.RuleFor(package.Id.Name);
        if (rule is null && AppCatalog.IsProtected(package.Id.Name)) return null;

        var label = rule?.Label ?? package.DisplayName;
        if (string.IsNullOrWhiteSpace(label)) label = package.Id.Name;
        return new(label, package.Id.FamilyName, VersionOf(package), rule, package.PublisherDisplayName,
            package.InstalledDate.LocalDateTime, package.InstalledPath);
    }

    /// <summary>Installed version, or "" when it is not installed.</summary>
    public static string Version(string family) => Main(family).FirstOrDefault() is { } package ? VersionOf(package) : "";

    public static string? DisplayName(string family)
    {
        try { return Main(family).FirstOrDefault()?.DisplayName; }
        catch (COMException) { return null; }
    }

    internal static void Remove(string family)
    {
        foreach (var package in Main(family).ToList())
            Finish(new PackageManager().RemovePackageAsync(package.Id.FullName).AsTask());
    }

    /// <summary>Brings an app back from the copy that Windows may still have.</summary>
    internal static void Register(string family) =>
        Finish(new PackageManager().RegisterPackageByFamilyNameAsync(family, null, DeploymentOptions.None, null, null).AsTask());

    static void Finish(Task<DeploymentResult> work)
    {
        var result = work.GetAwaiter().GetResult();
        if (result.ExtendedErrorCode is not { } error) return;
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorText) ? error.Message : result.ErrorText);
    }

    /// <summary>The app itself, without its language and scaling packages.</summary>
    static IEnumerable<Package> Main(string family) =>
        new PackageManager().FindPackagesForUser("", family).Where(p => !p.IsResourcePackage);

    static string VersionOf(Package package)
    {
        var v = package.Id.Version;
        return $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
    }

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
