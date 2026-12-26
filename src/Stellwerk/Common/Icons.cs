using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Stellwerk.Core.Apps;

namespace Stellwerk.Common;

/// <summary>Finds the picture of an app, once. Null means there is none, and the window shows a symbol instead.</summary>
public static class Icons
{
    const string PackagePrefix = "appx:", ProgramPrefix = "arp:";

    /// <summary>Reading waits for the disk most of the time, and .NET would start more and more threads meanwhile.</summary>
    const int AtOnce = 4;

    static readonly ConcurrentDictionary<string, Task<Picture?>> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly SemaphoreSlim Turns = new(AtOnce);

    /// <param name="picture">"appx:" plus a package family, or a file as in <see cref="ForFile"/>.</param>
    public static Task<Picture?> For(string? picture) =>
        picture?.StartsWith(PackagePrefix, StringComparison.Ordinal) == true
            ? ForPackage(picture[PackagePrefix.Length..])
            : ForFile(picture);

    /// <param name="file">A program or icon file, optionally with ",index" as the registry stores it.</param>
    public static Task<Picture?> ForFile(string? file) =>
        file is null ? Task.FromResult<Picture?>(null) : Cache.GetOrAdd(file, OfFileOrPackageAsync);

    public static Task<Picture?> ForPackage(string family) =>
        Cache.GetOrAdd(PackagePrefix + family, _ => ReadAsync(() => StoreLogo.Read(family)));

    public static Task<Picture?> ForProgram(DesktopProgram program) =>
        Cache.GetOrAdd(ProgramPrefix + program.Name, _ => ReadAsync(() => ProgramIcon.Find(program)));

    /// <summary>Helpers inside a Store app rarely have a picture of their own, but the app does.</summary>
    static async Task<Picture?> OfFileOrPackageAsync(string file)
    {
        if (await ReadAsync(() => IconFile.Read(file)).ConfigureAwait(false) is { } own) return own;
        return StorePackage.OfFile(file) is { } package ? await ForPackage(package.Family).ConfigureAwait(false) : null;
    }

    static async Task<Picture?> ReadAsync(Func<Picture?> read)
    {
        await Turns.WaitAsync().ConfigureAwait(false);
        try { return await Task.Run(() => TryRead(read)).ConfigureAwait(false); }
        finally { Turns.Release(); }
    }

    static Picture? TryRead(Func<Picture?> read)
    {
        try { return read(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or NotSupportedException
            or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
