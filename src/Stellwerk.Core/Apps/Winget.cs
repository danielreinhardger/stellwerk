using System.Text.RegularExpressions;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Apps;

/// <summary>The Windows package manager. It runs as a program of its own, and its answers are read as text.</summary>
public static partial class Winget
{
    public const int NoMatch = unchecked((int)0x8A150014);
    public const int RestartToFinish = unchecked((int)0x8A150109);

    /// <summary>
    /// The source with desktop programs. Every question names it, because winget otherwise also asks the Microsoft Store source, whose
    /// terms the user would have to accept first. This one has none.
    /// </summary>
    public const string Source = "winget";

    /// <summary>STELLWERK_WINGET runs a stand-in instead, for tests.</summary>
    static readonly string Program = Environment.GetEnvironmentVariable("STELLWERK_WINGET") is { Length: > 0 } standIn
        ? standIn
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");

    /// <param name="log">Gets what winget writes, without its progress drawings.</param>
    public static ToolResult Run(IEnumerable<string> arguments, Action<string>? log = null) =>
        CommandLineTool.Run(Existing(Program), [.. arguments, "--disable-interactivity"], line =>
        {
            if (!ProgressDrawing().IsMatch(line)) log?.Invoke("  " + line.Trim());
        });

    /// <summary>Never looks for another winget in PATH, because other programs can put files into some of those folders.</summary>
    static string Existing(string program) =>
        File.Exists(program) ? program : throw new InvalidOperationException("winget is not installed for this user.");

    public static List<WingetRow> Upgrades() => Rows("upgrade", "--include-unknown");
    public static List<WingetRow> Installed() => Rows("list");

    /// <summary>Installed version, or "" when it is not installed.</summary>
    public static string InstalledVersion(string id) =>
        Rows("list", "--id", id, "--exact").Find(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Version ?? "";

    static List<WingetRow> Rows(params string[] arguments) => RowsOf(Run([.. arguments, "--source", Source]));

    /// <summary>An empty list means that there is nothing, never that winget failed.</summary>
    internal static List<WingetRow> RowsOf(ToolResult result) => result.ExitCode is 0 or NoMatch
        ? WingetTable.Parse(result.Output).FindAll(r => r.Source == Source)
        : throw new InvalidOperationException(Explain(result));

    /// <summary>Fails when the user has not accepted the terms of the Microsoft Store source. Nobody else may do that.</summary>
    public static ToolResult InstallFromStore(string storeId, Action<string> log) =>
        Run(["install", "--id", storeId, "--source", "msstore", "--exact", "--accept-package-agreements"], log);

    /// <summary>Web pages winget knows for a program, such as its release notes, with winget's own names for them.</summary>
    public static List<(string Name, string Address)> Links(string id) =>
        ParseLinks(Run(["show", "--id", id, "--exact", "--source", Source]).Output);

    public static List<(string Name, string Address)> ParseLinks(string output) =>
        [.. Link().Matches(output)
            .Select(m => (Name: m.Groups[1].Value.Trim(), Address: m.Groups[2].Value))
            .Where(l => WorthReading().IsMatch(l.Name))
            .DistinctBy(l => l.Address)];

    /// <summary>What went wrong and what helps, for the codes people really meet.</summary>
    public static string Explain(ToolResult result) => (uint)result.ExitCode switch
    {
        0x8A15002B => "winget has no version that fits this installation. Programs like this usually update themselves when you open them.",
        0x8A150030 => "Its old version could not be removed, so the update stopped. "
            + "Close the program and everything that belongs to it, then try again.",
        0x8A150011 => "The download did not match its checksum, so it was not installed. This usually sorts itself out within a few days.",
        0x8A150012 => $"winget's source \"{Source}\" is not set up on this PC.",
        0x8A150046 => "Stellwerk does not accept the terms of the Microsoft Store source for you. "
            + "To read them and decide, run \"winget list --source msstore\" in a terminal, then try again.",
        0x8A150052 => "Its files could not be replaced, usually because the program is running. "
            + "Close it, or whatever started it, then try again.",
        0x8A150102 => "Another installation is running. Try again when it has finished.",
        0x8A15010C => "The installation was cancelled.",
        _ => $"winget reported: {LastSentence(result.Output)}",
    } + $" (0x{result.ExitCode:X8})";

    static string LastSentence(string output) => output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 3) ?? "no reason";

    [GeneratedRegex(@"^[\s\-\\|/█▒░▓▏▎▍▌▋▊▉]*$|[█▒]")] private static partial Regex ProgressDrawing();
    [GeneratedRegex(@"^\s*([^:\r\n]{3,40}):\s*(https://\S+)\s*$", RegexOptions.Multiline)] private static partial Regex Link();
    /// <summary>English and German, without licence, support and installer addresses.</summary>
    [GeneratedRegex("release notes|versionshinweise|homepage|startseite", RegexOptions.IgnoreCase)]
    private static partial Regex WorthReading();
}
