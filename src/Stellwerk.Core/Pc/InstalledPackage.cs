using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Stellwerk.Core.Pc;

/// <summary>A package from the Store or of Windows itself, for the user who runs this program.</summary>
public sealed partial class InstalledPackage
{
    static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(1);
    const string CurrentUser = "";

    readonly IPackage _package;
    readonly IPackageId _id;

    /// <summary>These calls need COM, which a thread of .NET does not always have ready.</summary>
    static InstalledPackage() => Marshal.ThrowExceptionForHR(CoIncrementMTAUsage(out _));

    InstalledPackage(IPackage package) => (_package, _id) = (package, package.GetId());

    public static IEnumerable<InstalledPackage> All() => Each(Manager().FindPackagesForUser(CurrentUser));
    public static IEnumerable<InstalledPackage> OfFamily(string family) => Each(Manager().FindPackagesForUser(CurrentUser, family));

    static IEnumerable<InstalledPackage> Each(IPackages packages)
    {
        var place = packages.First();
        for (var more = place.GetHasCurrent(); more; more = place.MoveNext()) yield return new(place.GetCurrent());
    }

    public string Name => _id.GetName();
    public string FamilyName => _id.GetFamilyName();
    public string FullName => _id.GetFullName();
    public string DisplayName => ((IPackage2)_package).GetDisplayName();
    public string Publisher => ((IPackage2)_package).GetPublisherDisplayName();
    public PackageSignature Signature => ((IPackage4)_package).GetSignatureKind();
    public DateTime Installed => DateTime.FromFileTime(((IPackage3)_package).GetInstalledDate());
    public string Folder => ((IPackage8)_package).GetInstalledPath();
    public bool IsFramework => _package.GetIsFramework();
    public bool IsOptional => ((IPackage4)_package).GetIsOptional();
    /// <summary>Only languages or pictures for another package.</summary>
    public bool IsResource => ((IPackage2)_package).GetIsResourcePackage();

    public string Version
    {
        get
        {
            var v = _id.GetVersion();
            return $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
        }
    }

    /// <summary>The picture of its entry in the Start menu, or that of the package when it has none.</summary>
    public byte[] ReadLogo(int size)
    {
        var (package, wanted) = ((IPackage8)_package, new LogoSize(size, size));
        var entries = package.GetAppListEntries();
        var logo = entries.GetSize() > 0 ? entries.GetAt(0).GetDisplayInfo().GetLogo(wanted) : package.GetLogo(wanted);
        var opening = logo.OpenRead();
        WaitFor((IAsyncInfo)opening);
        return ReadAll(opening.GetResults());
    }

    static unsafe byte[] ReadAll(IInspectable source)
    {
        Marshal.ThrowExceptionForHR(CreateStreamOverRandomAccessStream(source, typeof(IReadableStream).GUID, out var stream));
        var (all, part) = (new MemoryStream(), new byte[16 * 1024]);
        fixed (byte* start = part)
        {
            for (stream.Read(start, (uint)part.Length, out var read); read > 0; stream.Read(start, (uint)part.Length, out read))
                all.Write(part, 0, (int)read);
        }
        return all.ToArray();
    }

    public void Remove() => Finish(Manager().RemovePackage(FullName));

    /// <summary>Brings an app back from the copy that Windows may still have.</summary>
    public static void Register(string family)
    {
        const uint noOptions = 0;
        Finish(((IPackageManager5)Manager()).RegisterPackageByFamilyName(family, 0, noOptions, 0, 0));
    }

    static void Finish(IDeployment work)
    {
        WaitFor((IAsyncInfo)work);
        var result = work.GetResults();
        if (Marshal.GetExceptionForHR(result.GetExtendedErrorCode()) is not { } error) return;
        var reason = result.GetErrorText();
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(reason) ? error.Message : reason);
    }

    static void WaitFor(IAsyncInfo work)
    {
        while (work.GetStatus() == AsyncStatus.Started) Thread.Sleep(BetweenLooks);
    }

    static IPackageManager Manager()
    {
        Marshal.ThrowExceptionForHR(RoActivateInstance("Windows.Management.Deployment.PackageManager", out var manager));
        return manager;
    }

    [LibraryImport("combase.dll")] private static partial int CoIncrementMTAUsage(out nint cookie);
    [LibraryImport("combase.dll")]
    private static partial int RoActivateInstance([MarshalUsing(typeof(HString))] string type, out IPackageManager made);
    [LibraryImport("shcore.dll")]
    private static partial int CreateStreamOverRandomAccessStream(IInspectable source, in Guid id, out IReadableStream stream);
}
