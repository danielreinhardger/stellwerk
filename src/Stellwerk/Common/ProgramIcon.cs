using System.IO;
using System.Windows.Media;
using Stellwerk.Core.Apps;

namespace Stellwerk.Common;

/// <summary>Finds an icon for a desktop program: the one it registered, that of its shortcut, or one from its folder.</summary>
static class ProgramIcon
{
    const int MostFiles = 200, MostTries = 3;

    /// <summary>The shortcuts in the Start menu, by name.</summary>
    static readonly Lazy<Dictionary<string, string>> Shortcuts = new(ReadStartMenu);

    public static ImageSource? Find(DesktopProgram program) => Registered(program) ?? FromShortcut(program.Name) ?? FromFolder(program);

    static ImageSource? Registered(DesktopProgram program) => program.Icon is { } location ? IconFile.Read(location) : null;

    static ImageSource? FromShortcut(string program)
    {
        if (ShortcutTo(program) is not { } link) return null;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        var shortcut = shell.CreateShortcut(link);
        string icon = shortcut.IconLocation, target = shortcut.TargetPath;
        var hasOwnIcon = !icon.StartsWith(',');     // only ",0" means the icon of the target
        return (hasOwnIcon ? IconFile.Read(icon) : null) ?? (target != "" ? IconFile.Read(target) : null);
    }

    /// <summary>The shortcut of the same name, or the shortest that starts with it: "Blender 5.3" for "Blender".</summary>
    static string? ShortcutTo(string program) =>
        Shortcuts.Value.GetValueOrDefault(program)
        ?? Shortcuts.Value
            .Where(s => s.Key.StartsWith(program, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Key.Length)
            .Select(s => s.Value)
            .FirstOrDefault();

    static Dictionary<string, string> ReadStartMenu()
    {
        var shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var everywhere = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var menu in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
        {
            foreach (var link in Directory.EnumerateFiles(Environment.GetFolderPath(menu), "*.lnk", everywhere))
                shortcuts.TryAdd(Path.GetFileNameWithoutExtension(link), link);
        }
        return shortcuts;
    }

    /// <summary>Tries the programs in its folder: first those named like it, then the largest.</summary>
    static ImageSource? FromFolder(DesktopProgram program)
    {
        if (program.Folder is not { } folder || !Directory.Exists(folder)) return null;
        var nearby = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true };
        return new DirectoryInfo(folder).EnumerateFiles("*.exe", nearby)
            .Take(MostFiles)
            .Where(f => !f.Name.StartsWith("unins", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => program.Name.StartsWith(Path.GetFileNameWithoutExtension(f.Name), StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(f => f.Length)
            .Take(MostTries)
            .Select(f => IconFile.Read(f.FullName))
            .FirstOrDefault(icon => icon is not null);
    }
}
