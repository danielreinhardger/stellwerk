using Microsoft.Win32;
using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Details;

/// <summary>What is known about installed apps and their updates.</summary>
public sealed class AppDetails(Journal journal)
{
    public IReadOnlyList<Fact> OfStoreApp(StoreApp app)
    {
        var package = StorePackage.NameOf(app.Family);
        return new FactSheet
        {
            { "Running", Running(file => IsPartOf(package, file)) },
            { "Last opened", LastOpened() },
            { "Installed", app.Installed is { } time ? Format.When(time) : null },
            { "From", app.Publisher },
            { "Version", app.Version },
            { "Last change here", Describe.LastChange(journal, StoreAppOperation.Id, app.Family) },
            { "Folder", app.Folder },
            { "Package", app.Family },
        };
    }

    public IReadOnlyList<Fact> OfDesktopProgram(DesktopProgram program, WingetRow row)
    {
        var folder = FolderOf(program);
        return new FactSheet
        {
            { "Running", RunningIn(folder) },
            { "Last opened", LastOpened() },
            { "Installed", program.Installed is { } day ? $"{day:d}" : null },
            { "From", program.Publisher },
            { "Version", row.Version },
            { "Last change here", Describe.LastChange(journal, WingetOperation.Id, row.Id) },
            { "Folder", folder },
            { "winget name", row.Id },
        };
    }

    /// <param name="program">Null when Windows does not list the program.</param>
    public IReadOnlyList<Fact> OfUpdate(WingetRow row, DesktopProgram? program)
    {
        var facts = new FactSheet
        {
            { "Installed now", row.Version + (program?.Installed is { } day ? $", since {day:d}" : "") },
            { "New version", row.Available },
            { "Running", RunningIn(FolderOf(program)) },
            { "Last change here", Describe.LastChange(journal, WingetOperation.Id, row.Id) },
        };
        foreach (var (name, address) in Winget.Links(row.Id)) facts.Add(name, address);
        facts.Add("winget name", row.Id);
        return facts;
    }

    static bool IsPartOf(string package, string file) =>
        StorePackage.OfFile(file)?.Name.Equals(package, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The program's own folder with a backslash at the end. Null when it is unknown or a whole drive.</summary>
    internal static string? FolderOf(DesktopProgram? program)
    {
        var folder = program?.Folder?.TrimEnd('\\') + '\\';
        return folder.Length > @"C:\".Length ? folder : null;
    }

    static string? RunningIn(string? folder) =>
        folder is null ? null : Running(file => file.StartsWith(folder, StringComparison.OrdinalIgnoreCase));

    /// <param name="isPartOfIt">Whether a program file belongs to the app.</param>
    internal static string Running(Func<string, bool> isPartOfIt)
    {
        var processes = ProcessTable.Read().All.Where(p => ProcessDetails.PathOf(p.Pid) is { } file && isPartOfIt(file)).ToList();
        if (processes.Count == 0) return "No";
        return $"Since {Format.Since(processes.Min(p => p.Created))}. {Format.Bytes(processes.Sum(p => p.Memory))} of memory.";
    }

    /// <summary>Explains why Stellwerk cannot tell. Null while Windows keeps its record of opened apps.</summary>
    static string? LastOpened()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
        return key?.GetValue("Start_TrackProgs") is 0
            ? "Unknown. Windows' record of opened apps is switched off on this PC."
            : null;
    }
}
