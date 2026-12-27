using Microsoft.Win32;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Apps;

/// <summary>Microsoft's online storage. Its files can be online only, so it must not go while a folder of the user is inside it.</summary>
public static class OneDrive
{
    public const string WingetId = "Microsoft.OneDrive";

    static readonly Environment.SpecialFolder[] OfTheUser =
    [
        Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures,
        Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos,
    ];

    /// <summary>Throws when it holds the desktop, the documents or the like, which it offers under the name of a backup.</summary>
    internal static void MustBeEmpty()
    {
        if (Inside(SyncedFolders(), OfTheUser.Select(Environment.GetFolderPath)) is not { Count: > 0 } inside) return;
        throw new InvalidOperationException($"{string.Join(", ", inside)} {(inside.Count == 1 ? "is" : "are")} inside OneDrive. "
            + "Turn off the backup of folders in the settings of OneDrive first, so that no file is left online only.");
    }

    /// <summary>The names of the folders that are part of a synced one.</summary>
    internal static IReadOnlyList<string> Inside(IReadOnlyCollection<string> synced, IEnumerable<string> folders) =>
        [.. folders.Where(folder => synced.Any(s => IsWithin(folder, s))).Select(folder => Path.GetFileName(folder.TrimEnd('\\')))];

    static bool IsWithin(string folder, string synced) =>
        (folder.TrimEnd('\\') + '\\').StartsWith(synced.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Removes what its uninstaller leaves behind: the setup program, logs, the variable with its folder, and that folder if there is
    /// nothing in it. Files of the user are never touched, and what is still in use stays.
    /// </summary>
    /// <param name="synced">Read before it was uninstalled, because the uninstaller forgets the accounts.</param>
    internal static void RemoveTraces(IReadOnlyCollection<string> synced)
    {
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\OneDrive");
        if (!File.Exists(Path.Combine(home, "OneDrive.exe"))) RemoveWhatIsFree(home);
        foreach (var folder in synced) RemoveIfEmpty(folder);
        using var variables = Registry.CurrentUser.OpenSubKey("Environment", writable: true);
        foreach (var name in variables?.GetValueNames().Where(n => n.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase)) ?? [])
            if (variables!.GetValue(name) is string path && !Directory.Exists(path)) variables.DeleteValue(name);
    }

    internal static void RemoveWhatIsFree(string folder)
    {
        if (!Directory.Exists(folder) || LocalPath.IsLink(folder)) return;
        foreach (var inner in Directory.GetDirectories(folder)) RemoveWhatIsFree(inner);
        foreach (var file in Directory.GetFiles(folder)) Try(() => File.Delete(file));
        Try(() => Directory.Delete(folder));
    }

    /// <summary>The file that only gives the folder its picture does not count.</summary>
    internal static void RemoveIfEmpty(string folder)
    {
        const string look = "desktop.ini";
        if (!Directory.Exists(folder) || LocalPath.IsLink(folder)) return;
        if (Directory.EnumerateFileSystemEntries(folder).Any(entry => Path.GetFileName(entry) != look)) return;
        Try(() =>
        {
            File.Delete(Path.Combine(folder, look));
            // Windows marks folders with a picture of their own as read-only, and then does not delete them.
            File.SetAttributes(folder, FileAttributes.Directory);
            Directory.Delete(folder);
        });
    }

    static void Try(Action remove)
    {
        try { remove(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* in use or protected, so it stays */ }
    }

    /// <summary>One for each account, also for one that has signed out.</summary>
    internal static List<string> SyncedFolders()
    {
        using var accounts = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
        var found = new List<string>();
        foreach (var name in accounts?.GetSubKeyNames() ?? [])
        {
            using var account = accounts!.OpenSubKey(name);
            if (account?.GetValue("UserFolder") is string { Length: > 0 } folder) found.Add(folder);
        }
        return found;
    }
}
