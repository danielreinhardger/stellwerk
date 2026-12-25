using System.Diagnostics;

namespace Stellwerk.Core.Pc;

/// <summary>What a program file says about itself. Null where it says nothing or cannot be read.</summary>
public sealed record ProgramFile(string? Description, string? Company, string? Version)
{
    public static ProgramFile Read(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return new(Filled(info.FileDescription), Filled(info.CompanyName), Filled(info.ProductVersion?.Split('+')[0]));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(null, null, null); }
    }

    /// <summary>The name people know a program by, or else the file's name.</summary>
    public static string? NameOf(string? path) => path is null ? null : Read(path).Description ?? Path.GetFileNameWithoutExtension(path);

    static string? Filled(string? text) => text?.Trim() is { Length: > 0 } filled ? filled : null;
}
