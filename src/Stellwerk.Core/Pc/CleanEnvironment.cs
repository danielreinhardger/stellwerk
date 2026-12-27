using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Stellwerk.Core.Pc;

/// <summary>
/// The variables for a program that gets administrator rights. Windows hands it those of the user as well, which any program of the user
/// can set, and some of them make programs load a file of someone's choice or keep their temporary files where others can swap them.
/// </summary>
public static partial class CleanEnvironment
{
    const string OfThePc = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    /// <summary>The second and third only last until the user signs out.</summary>
    static readonly string[] OfTheUser =
        ["Environment", "Volatile Environment", $@"Volatile Environment\{Process.GetCurrentProcess().SessionId}"];

    /// <summary>Everything a script of Windows can expect, from places that only administrators can change.</summary>
    public static Dictionary<string, string> Variables()
    {
        var windows = Folder(Environment.SpecialFolder.Windows);
        var system = Environment.SystemDirectory;
        var home = Folder(Environment.SpecialFolder.UserProfile);
        var programs = Folder(Environment.SpecialFolder.ProgramFiles);
        var drive = Path.GetPathRoot(windows)!.TrimEnd('\\');
        var temporary = Path.Combine(windows, "SystemTemp");        // only administrators and Windows can write or read here
        return new(OfPc(), StringComparer.OrdinalIgnoreCase)
        {
            ["SystemRoot"] = windows,
            ["windir"] = windows,
            ["SystemDrive"] = drive,
            ["ComSpec"] = Path.Combine(system, "cmd.exe"),
            ["Path"] = string.Join(';', system, windows, Path.Combine(system, "Wbem"), Path.Combine(system, @"WindowsPowerShell\v1.0")),
            ["PATHEXT"] = ".COM;.EXE;.BAT;.CMD",
            ["TEMP"] = temporary,
            ["TMP"] = temporary,
            ["ProgramFiles"] = programs,
            ["ProgramW6432"] = programs,
            ["ProgramFiles(x86)"] = Folder(Environment.SpecialFolder.ProgramFilesX86),
            ["CommonProgramFiles"] = Folder(Environment.SpecialFolder.CommonProgramFiles),
            ["CommonProgramW6432"] = Folder(Environment.SpecialFolder.CommonProgramFiles),
            ["CommonProgramFiles(x86)"] = Folder(Environment.SpecialFolder.CommonProgramFilesX86),
            ["ProgramData"] = ProgramData,
            ["ALLUSERSPROFILE"] = ProgramData,
            ["PUBLIC"] = Path.GetDirectoryName(Folder(Environment.SpecialFolder.CommonDocuments)) ?? "",
            ["USERPROFILE"] = home,
            ["HOMEDRIVE"] = drive,
            ["HOMEPATH"] = home.StartsWith(drive, StringComparison.OrdinalIgnoreCase) ? home[drive.Length..] : @"\",
            ["APPDATA"] = Folder(Environment.SpecialFolder.ApplicationData),
            ["LOCALAPPDATA"] = Folder(Environment.SpecialFolder.LocalApplicationData),
            ["USERNAME"] = Environment.UserName,
            ["USERDOMAIN"] = Environment.UserDomainName,
            ["COMPUTERNAME"] = Environment.MachineName,
        };
    }

    /// <summary>
    /// For a program that already runs with administrator rights: forgets what the user's programs have set. Windows expands paths with
    /// these variables, such as those of services.
    /// </summary>
    public static void Use()
    {
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()) Environment.SetEnvironmentVariable(name, null);
        foreach (var (name, value) in Variables()) Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>
    /// The folder for the data of all users. Windows needs the variable SystemDrive to answer this one, the helper starts by forgetting all
    /// variables, and an empty answer stays for good. So this looks where Windows would.
    /// </summary>
    public static string ProgramData { get; } = ReadProgramData();

    static string ReadProgramData()
    {
        const string drive = "%SystemDrive%";
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList");
        var path = key?.GetValue("ProgramData", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
        return (path ?? drive + @"\ProgramData")
            .Replace(drive, Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    static string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);

    /// <summary>What describes the PC, such as the kind of processor. Of the rest, only the user's copy could have been changed.</summary>
    static Dictionary<string, string> OfPc()
    {
        using var key = Registry.LocalMachine.OpenSubKey(OfThePc);
        return (key?.GetValueNames() ?? []).Where(name => Hardware().IsMatch(name))
            .ToDictionary(name => name, name => key!.GetValue(name)?.ToString() ?? "", StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The first variable of this user that makes .NET load a foreign file, or null. A program for the normal .NET cannot do anything about
    /// it, because .NET reads them first. The native Stellwerk only knows the last one, and the helper empties its variables before that
    /// one counts. That depends on what .NET does when, so Stellwerk also does not ask for administrator rights while there is one.
    /// </summary>
    public static string? Intruder()
    {
        return OfTheUser.SelectMany(Names).FirstOrDefault(name => FirstIntruder([name]) is not null);

        static string[] Names(string path)
        {
            using var key = Registry.CurrentUser.OpenSubKey(path);
            return key?.GetValueNames() ?? [];
        }
    }

    internal static string? FirstIntruder(IEnumerable<string> names) => names.FirstOrDefault(name => LoadsFiles().IsMatch(name));

    [GeneratedRegex("^(OS|PROCESSOR_.+|NUMBER_OF_PROCESSORS|FIRMWARE_TYPE)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hardware();
    [GeneratedRegex("^(COR|CORECLR|DOTNET|COMPlus)_(.*PROFIL.*|STARTUP_HOOKS|ADDITIONAL_DEPS|SHARED_STORE|GCName|GCPath"
        + "|SYSTEM_GLOBALIZATION_APPLOCALICU)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LoadsFiles();
}
