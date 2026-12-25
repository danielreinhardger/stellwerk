using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Settings;

namespace Stellwerk.Details;

/// <summary>Answers that the details of several kinds of entries give. Null when there is nothing to say.</summary>
static class Describe
{
    const int MostUses = 4;
    static readonly TimeSpan Moment = TimeSpan.FromMinutes(1);

    /// <summary>Where a program file is, who made it and its version.</summary>
    public static string File(string path)
    {
        var file = ProgramFile.Read(path);
        var version = file.Version is null ? null : "version " + file.Version;
        var origin = string.Join(", ", new[] { file.Company, version }.OfType<string>());
        return origin == "" ? path : $"{path}\n{origin}";
    }

    /// <summary>What Stellwerk last did to this, and what became of it.</summary>
    public static string? LastChange(Journal journal, string operation, string target)
    {
        if (journal.Read().LastChange(operation, target) is not { } last) return null;
        var item = last.Item;
        // The states of a setting are registry values as JSON, which nobody wants to read here.
        var change = operation == SettingOperation.Id ? "Set" : item.After == "" ? "Uninstalled" : $"{item.Before} → {item.After}";
        var outcome = item.Status switch
        {
            ItemStatus.Failed => $". Did not work: {item.Message}",
            ItemStatus.Undone => ", undone since",
            _ => "",
        };
        return $"{Format.When(last.Set.Time)}: {change}{outcome}";
    }

    public static string Activity(RunningItem item)
    {
        var cpu = TimeSpan.FromMilliseconds(item.Processes.Sum(p => p.CpuMs));
        var time = cpu.TotalMinutes >= 2 ? $"{cpu.TotalMinutes:0} minutes"
            : cpu.TotalSeconds < 0.1 ? "Less than 0.1 seconds"
            : $"{cpu.TotalSeconds:0.0} seconds";
        var wakes = item.Wakes < 0.5 ? "less than once" : item.Wakes < 1.5 ? "about once" : $"about {item.Wakes:0} times";
        return $"{time} of CPU time since it started. Right now it wakes up {wakes} a second.";
    }

    public static string? UsedNow(RunningItem? item)
    {
        if (item?.State != RunState.InUse) return null;
        if (item.By is not { } user) return "It is working on its own";
        return user.Path is null ? user.Name : $"{user.Name}\n{user.Path}";
    }

    /// <param name="item">Set while it runs. What uses it right now has a line of its own and is left out here.</param>
    public static string? UsedBefore(UsageLog usage, string id, RunningItem? item)
    {
        var isInUse = item?.State == RunState.InUse;
        var past = usage.Of(id).Where(use => !isInUse || DateTime.Now - use.Last > Moment).Take(MostUses).ToList();
        if (past.Count > 0) return string.Join("\n", past.Select(Past));
        return isInUse ? null : $"Not seen yet. Stellwerk has watched since {Format.When(usage.Since)}, but only while it is open.";
    }

    static string Past(Use use)
    {
        var length = use.Last - use.First;
        var duration = length > Moment ? $", for {Format.Duration(length)}" : "";
        var user = use.By == "" ? "worked on its own" : use.By;
        var place = use.Path is null ? "" : $" ({use.Path})";
        return $"{Format.When(use.First)}{duration}: {user}{place}";
    }
}
