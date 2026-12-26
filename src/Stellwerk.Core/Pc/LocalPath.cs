namespace Stellwerk.Core.Pc;

/// <summary>
/// Paths that come from someone else. Opening a file on another PC signs in there with the account of whoever runs this program, and
/// whoever runs that PC could use this.
/// </summary>
public static class LocalPath
{
    /// <summary>The full path, for something that is about to be opened with administrator rights.</summary>
    public static string Require(string path)
    {
        var full = Path.GetFullPath(path);
        if (LeavesThisPc(full)) throw new InvalidOperationException("Stellwerk only opens files of this PC with administrator rights.");
        return full;
    }

    /// <summary>Follows links without opening what they lead to. Some people keep their profile on another drive that way.</summary>
    static bool LeavesThisPc(string path, int links = 0)
    {
        const int most = 10;
        if (links > most || !IsLocal(path)) return true;
        for (var end = path.IndexOf('\\', 3); ; end = path.IndexOf('\\', end + 1))
        {
            var part = end < 0 ? path : path[..end];
            if (new FileInfo(part).LinkTarget is { } target)
                return LeavesThisPc(Path.GetFullPath(target, Path.GetDirectoryName(part)!) + path[part.Length..], links + 1);
            if (IsLink(part)) return true;      // does not say where it leads
            if (end < 0) return false;
        }
    }

    /// <param name="path">A full path. It is not opened, and links in it are not followed.</param>
    public static bool IsLocal(string path) =>
        path.Length > 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\'
        && new DriveInfo(path[..3]).DriveType is not (DriveType.Network or DriveType.NoRootDirectory);

    /// <summary>True when anything on the way from a folder down to a path is a link. Nothing behind the first one is touched.</summary>
    public static bool HasLinkBelow(string folder, string path)
    {
        var part = folder;
        foreach (var name in Path.GetRelativePath(folder, path).Split('\\'))
            if (IsLink(part = Path.Combine(part, name))) return true;
        return false;
    }

    /// <summary>True when the file or folder is a link, which can lead to another PC. False when it does not exist.</summary>
    public static bool IsLink(string path)
    {
        const FileAttributes missing = (FileAttributes)(-1);
        var attributes = new FileInfo(path).Attributes;
        return attributes != missing && attributes.HasFlag(FileAttributes.ReparsePoint);
    }
}
