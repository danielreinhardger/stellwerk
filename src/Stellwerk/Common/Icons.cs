using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Stellwerk.Core.Apps;

namespace Stellwerk.Common;

/// <summary>Finds the picture of an app, once. Null means there is none, and the window shows a symbol instead.</summary>
public static class Icons
{
    const string PackagePrefix = "appx:", ProgramPrefix = "arp:";

    static readonly ConcurrentDictionary<string, Task<ImageSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="picture">"appx:" plus a package family, or a file as in <see cref="ForFile"/>.</param>
    public static Task<ImageSource?> For(string? picture) =>
        picture?.StartsWith(PackagePrefix, StringComparison.Ordinal) == true
            ? ForPackage(picture[PackagePrefix.Length..])
            : ForFile(picture);

    /// <param name="file">A program or icon file, optionally with ",index" as the registry stores it.</param>
    public static Task<ImageSource?> ForFile(string? file) =>
        file is null ? Task.FromResult<ImageSource?>(null) : Get(file, () => IconFile.Read(file) ?? OfPackageAround(file));

    public static Task<ImageSource?> ForPackage(string family) => Get(PackagePrefix + family, () => StoreLogo.Read(family));

    public static Task<ImageSource?> ForProgram(DesktopProgram program) =>
        Get(ProgramPrefix + program.Name, () => ProgramIcon.Find(program));

    /// <summary>Helpers inside a Store app rarely have a picture of their own, but the app does.</summary>
    static ImageSource? OfPackageAround(string file) =>
        StorePackage.OfFile(file) is { } package ? ForPackage(package.Family).GetAwaiter().GetResult() : null;

    static Task<ImageSource?> Get(string key, Func<ImageSource?> read) => Cache.GetOrAdd(key, _ => Task.Run(() => TryRead(read)));

    static ImageSource? TryRead(Func<ImageSource?> read)
    {
        try { return read(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or NotSupportedException
            or ArgumentException or FileFormatException or InvalidOperationException)
        {
            return null;
        }
    }
}
