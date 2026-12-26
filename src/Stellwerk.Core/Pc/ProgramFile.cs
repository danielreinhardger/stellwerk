using System.Diagnostics;

namespace Stellwerk.Core.Pc;

/// <summary>What a program file says about itself. Null where it says nothing or cannot be read.</summary>
public sealed record ProgramFile(string? Description, string? Company, string? Version)
{
    static readonly ProgramFile Unknown = new(null, null, null);

    /// <param name="path">Often the program of another user, so it is only opened when it is on this PC.</param>
    public static ProgramFile Read(string path)
    {
        if (!LocalPath.IsLocal(path)) return Unknown;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return new(Filled(info.FileDescription), Filled(info.CompanyName), Filled(info.ProductVersion?.Split('+')[0]));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Unknown; }
    }

    /// <summary>The name people know a program by, or else the file's name.</summary>
    public static string? NameOf(string? path) => path is null ? null : Read(path).Description ?? Path.GetFileNameWithoutExtension(path);

    static string? Filled(string? text) => text?.Trim() is { Length: > 0 } filled ? filled : null;
}
