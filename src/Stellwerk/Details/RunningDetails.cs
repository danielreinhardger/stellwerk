using Stellwerk.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;

namespace Stellwerk.Details;

/// <summary>What is known about something that runs in the background.</summary>
public sealed class RunningDetails(ServiceDetails services, UsageLog usage)
{
    const int LongestCommand = 400;
    static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public IReadOnlyList<Fact> Of(RunningItem item) => item.Service is { } service ? services.Of(service, item) : OfProgram(item);

    IReadOnlyList<Fact> OfProgram(RunningItem item)
    {
        var first = item.Processes.MinBy(p => p.Created)!;
        return new FactSheet
        {
            { "Used right now", Describe.UsedNow(item) },
            { "Used before", Describe.UsedBefore(usage, item.Id, item) },
            { "Running since", Format.Since(item.Since) },
            { "Started by", StartedBy(first) },
            { "Started in", StartedIn(first) },
            { "Activity", Describe.Activity(item) },
            { item.Processes.Count == 1 ? "Process" : "Processes", ProcessesOf(item) },
            { "File", item.File is { } file ? Describe.File(file) : null },
            { "Command", Shortened(ProcessDetails.CommandLineOf(first.Pid)) },
        };
    }

    static string StartedBy(ProcessEntry process)
    {
        if (ProcessTable.Read().ParentOf(process) is not { } parent) return "A program that has ended since";
        return ProgramFile.NameOf(ProcessDetails.PathOf(parent.Pid)) ?? parent.Name;
    }

    /// <summary>Most programs start in a folder of Windows, which says nothing about them.</summary>
    static string? StartedIn(ProcessEntry process) =>
        ProcessDetails.FolderOf(process.Pid) is { } folder && !folder.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase)
            ? folder
            : null;

    /// <summary>"node.exe 1200, 1204, python.exe 88"</summary>
    internal static string ProcessesOf(RunningItem item) =>
        string.Join(", ", item.Processes.GroupBy(p => p.Name).Select(same => $"{same.Key} {string.Join(", ", same.Select(p => p.Pid))}"));

    internal static string? Shortened(string? command) => command?.Length > LongestCommand ? command[..LongestCommand] + "…" : command;
}
