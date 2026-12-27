using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;

namespace Stellwerk.Core.Topics;

public enum PartKind { App, Service, Task, Setting }

/// <summary>One thing on this PC that belongs to a topic.</summary>
/// <param name="Now">Its present state in a few words.</param>
/// <param name="IsOff">Nothing is left to do.</param>
/// <param name="Plan">Turns it off, or uninstalls it.</param>
public sealed record TopicPart(PartKind Kind, string Title, string Now, bool IsOff, Func<ChangeItem> Plan);

/// <summary>Finds out how much of a topic is there and still on.</summary>
public static class TopicReport
{
    /// <summary>What this Windows does not have is left out, also apps that are not installed.</summary>
    /// <param name="installed">The Store apps of this user.</param>
    /// <param name="programs">The names of the desktop programs. Asking winget would take a second.</param>
    public static IReadOnlyList<TopicPart> Read(Topic topic, IReadOnlyList<StoreApp> installed, IReadOnlyCollection<string> programs) =>
    [
        .. installed.Where(app => app.Rule is { } rule && topic.Apps.Contains(rule.Package)).Select(Of),
        .. AppCatalog.Rules.Where(rule => topic.Apps.Contains(rule.Package) && programs.Contains(rule.Program)).Select(OfProgram),
        .. topic.Services.Select(OfService).OfType<TopicPart>(),
        .. topic.Tasks.Select(OfTask).OfType<TopicPart>(),
        .. SettingCatalog.Rules.Where(rule => topic.Settings.Contains(rule.Id)).Select(Of),
    ];

    static TopicPart Of(StoreApp app) => new(PartKind.App, app.Label, "Installed", IsOff: false, () => StoreAppOperation.PlanRemoval(app));

    static TopicPart OfProgram(AppRule rule) =>
        new(PartKind.App, rule.Label, "Installed", IsOff: false, () => WingetOperation.PlanRemoval(rule.Package, rule.Label));

    static TopicPart? OfService(string name) => ServiceReport.Find(name) is not { } service ? null
        : new(PartKind.Service, service.Display, service.Start, service.Start == StartType.Disabled,
            () => ServiceOperation.Plan(name, StartType.Disabled));

    static TopicPart? OfTask(string path) => new WindowsTask(path).IsEnabled is not { } isOn ? null
        : new(PartKind.Task, TaskOperation.NameOf(path), isOn ? "On" : "Off", !isOn, () => TaskOperation.PlanOff(path));

    static TopicPart Of(SettingRule rule)
    {
        var (matching, all) = (rule.Matching(), rule.Values.Count);
        return new(PartKind.Setting, rule.Title, $"{matching} of {all} set", matching == all, () => SettingOperation.Plan(rule));
    }
}
