using Stellwerk.Core.Apps;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>
/// Finds programs of this user that run without a window, and judges them by Stellwerk's list. A program and everything it started
/// count as one, so a tool that belongs to an open program never shows up.
/// </summary>
public sealed class BackgroundPrograms(IProgramFacts facts, ActivityMonitor activity, IReadOnlyList<ProgramRule> rules)
{
    /// <summary>Short-lived tools come and go.</summary>
    static readonly TimeSpan OldEnough = TimeSpan.FromMinutes(1);

    static readonly HashSet<string> Shell = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "svchost.exe", "services.exe", "sihost.exe", "userinit.exe", "winlogon.exe", "wininit.exe",
        "csrss.exe", "smss.exe", "taskhostw.exe",
    };

    static readonly string[] PartsOfWindows =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\",
        Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles) + @"\microsoft shared\",
    ];

    readonly List<ProgramRule> _standalone = [.. rules.Where(r => r.Standalone)];

    sealed record Found(string Path, ProgramRule? Rule, IReadOnlyList<ProcessEntry> Processes);

    /// <param name="services">Ids of processes that run services.</param>
    /// <param name="withWindow">Ids of processes that show a window.</param>
    public List<RunningItem> Find(ProcessTable table, IReadOnlySet<int> services, IReadOnlySet<int> withWindow)
    {
        var own = RootOf(table.Me, table);
        return
        [
            .. table.All.Where(p => p.Session == table.Me.Session && !Shell.Contains(p.Name))
                .GroupBy(p => HeadOf(p, table))
                .Where(family => family.Key != own && !services.Contains(family.Key.Pid))
                .Where(family => !family.Any(p => withWindow.Contains(p.Pid) || services.Contains(p.Pid)))
                .Select(family => Recognise(family.Key, [.. family], table)).OfType<Found>()
                .GroupBy(found => (found.Path.ToLowerInvariant(), found.Rule))
                .Select(same => Describe(same.First(), [.. same.SelectMany(f => f.Processes)], table)),
        ];
    }

    /// <summary>The program that a process counts for.</summary>
    ProcessEntry HeadOf(ProcessEntry process, ProcessTable table) =>
        table.WithAncestors(process).FirstOrDefault(p => _standalone.Exists(r => r.IsFor(p))) ?? RootOf(process, table);

    /// <summary>The topmost program that started this one, below the Windows shell.</summary>
    public static ProcessEntry RootOf(ProcessEntry process, ProcessTable table) =>
        table.WithAncestors(process).TakeWhile((p, n) => n == 0 || !Shell.Contains(p.Name)).Last();

    /// <summary>Null for everything that should not be listed.</summary>
    Found? Recognise(ProcessEntry root, IReadOnlyList<ProcessEntry> family, ProcessTable table)
    {
        if (facts.PathOf(root) is not { } path) return null;       // runs with more rights
        var rule = rules.FirstOrDefault(r => Applies(r, root, table));
        return rule is null && !IsWorthShowing(root, path) ? null : new(path, rule, family);
    }

    bool Applies(ProgramRule rule, ProcessEntry process, ProcessTable table)
    {
        if (!rule.IsFor(process)) return false;
        if (rule.Leftover && table.ParentOf(process) is not null) return false;
        return rule.CommandLine is null || rule.Fits(facts.CommandLineOf(process));
    }

    /// <summary>Whether a program that is not on the list may be offered to the user.</summary>
    static bool IsWorthShowing(ProcessEntry process, string path) =>
        !(StorePackage.OfFile(path) is { } package && AppCatalog.IsProtected(package.Name))
        && !PartsOfWindows.Any(part => path.StartsWith(part, StringComparison.OrdinalIgnoreCase))
        && DateTime.Now - process.Created >= OldEnough;

    RunningItem Describe(Found found, IReadOnlyList<ProcessEntry> processes, ProcessTable table)
    {
        var rule = found.Rule;
        var user = rule?.UsedWith is { } companions
            ? table.All.Where(p => p.Session == processes[0].Session)
                .FirstOrDefault(p => companions.Contains(p.Program, StringComparer.OrdinalIgnoreCase))
            : null;
        return new()
        {
            Id = RunningItem.IdOfProgram(found.Path, rule),
            Key = rule is null ? null : Closable.KeyOf(rule),
            Name = rule?.Name ?? ProgramFile.NameOf(found.Path)!,
            State = rule is null ? RunState.Unknown : user is not null || processes.Any(activity.IsBusy) ? RunState.InUse : RunState.Idle,
            Processes = processes,
            Rule = rule,
            What = rule?.What ?? facts.OriginOf(found.Path),
            Back = rule?.Back ?? "",
            By = user is null ? null : User.Of(user, facts.PathOf(user)),
            File = found.Path,
            Glyph = rule?.Glyph,
            Picture = rule?.Picture ?? found.Path,
            Wakes = processes.Sum(p => activity.WakesOf(p.Pid)),
        };
    }
}
