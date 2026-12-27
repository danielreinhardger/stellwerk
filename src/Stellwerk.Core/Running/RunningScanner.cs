using Stellwerk.Core.Apps;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>The state of the PC at one look, and what is to be gained.</summary>
/// <param name="Items">What runs in the background, largest first.</param>
public sealed record Scan(IReadOnlyList<RunningItem> Items, PcLoad Load, Forecast Forecast);

/// <summary>Looks at what runs in the background. Keep one instance: activity is the difference between two looks.</summary>
public sealed class RunningScanner
{
    readonly UsageLog? _usage;
    readonly bool _isManaged;
    readonly ActivityMonitor _activity = new();
    readonly ProgramFacts _facts = new();
    readonly BackgroundPrograms _programs;
    readonly ServiceUsers _serviceUsers = new(ServiceCatalog.Default.OnDemand.Select(r => r.Idle!));
    Dictionary<string, User?> _users = [];

    /// <param name="usage">Where to note who uses what. Null = take no notes.</param>
    /// <param name="isManaged">Nothing is recommended on a PC of a company, so there is nothing to forecast either.</param>
    public RunningScanner(UsageLog? usage = null, bool isManaged = false)
    {
        (_usage, _isManaged) = (usage, isManaged);
        _programs = new(_facts, _activity, ProgramCatalog.Rules);
    }

    /// <param name="deep">
    /// Also look up who uses each service. That takes most of a second the first time, so do it now and then and not on every refresh.
    /// </param>
    public Scan Look(bool deep)
    {
        var table = ProcessTable.Read();
        var running = ServiceTable.Read();
        _activity.Look(table, DateTime.UtcNow);
        _facts.Forget(table);

        var services = OnRequest(running);
        if (deep) _users = _serviceUsers.Find(services.Where(s => s.Rule.Idle is not null).Select(Watch), table);
        List<RunningItem> items =
        [
            .. services.Select(s => Describe(s.Rule, s.Service, table, running)).OfType<RunningItem>(),
            .. _programs.Find(table, running.Select(s => s.Pid).ToHashSet(), OpenWindows.Owners()),
        ];
        if (deep) Note(items);

        var idle = items.FindAll(i => i.State == RunState.Idle);
        return new(
            [.. items.OrderByDescending(i => i.Memory)],
            PcLoad.Of(table, running, Memory.Read()),
            Forecast.Of(table, running, idle, _isManaged ? [] : ServiceReport.Open(), UnwantedApps(table), _activity.WakesOf));
    }

    /// <summary>Running services from the list that should only run when something asks for them.</summary>
    static List<(ServiceRule Rule, RunningService Service)> OnRequest(IEnumerable<RunningService> running) =>
    [
        .. running.Select(s => (Rule: ServiceCatalog.Default.RuleFor(s.Name)!, Service: s))
            .Where(s => s.Rule?.Target == StartType.Manual),
    ];

    static WatchedService Watch((ServiceRule Rule, RunningService Service) s) => new(s.Rule.Name, s.Rule.Idle!, s.Service.Pid);

    RunningItem? Describe(ServiceRule rule, RunningService service, ProcessTable table, IReadOnlyCollection<RunningService> running)
    {
        if (table.Find(service.Pid) is not { } process) return null;
        var user = _users.GetValueOrDefault(rule.Name);
        var isShared = ServiceTable.SharesProcess(running, service.Name);
        return new()
        {
            Id = RunningItem.IdOfService(rule.Name),
            Key = rule.Idle is null ? null : Closable.KeyOf(rule),
            Service = rule.Name,
            Name = rule.Title ?? service.Display,
            State = rule.Idle is null || !service.CanStop ? RunState.Fixed
                : user is not null ? RunState.InUse
                : isShared ? RunState.Fixed
                : _activity.IsBusy(process) ? RunState.InUse
                : RunState.Idle,
            Stays = rule.Stays ?? (isShared ? OnDemandServices.Shared : null),
            Processes = [process],
            SharedWith = running.Count(s => s.Pid == service.Pid) - 1,
            What = rule.For ?? rule.Lose,
            Back = rule.Back ?? "",
            By = user,
            Glyph = rule.Glyph,
            Picture = ServiceReport.PictureOf(rule.Name),
            Wakes = _activity.WakesOf(process.Pid),
        };
    }

    void Note(IEnumerable<RunningItem> items)
    {
        if (_usage is null) return;
        foreach (var item in items.Where(i => i.State == RunState.InUse))
            _usage.Seen(item.Id, item.By?.Name ?? "", item.By?.Path, DateTime.Now);
        _usage.Save();
    }

    /// <summary>Processes of apps that Stellwerk recommends to remove, by app.</summary>
    ILookup<string, int> UnwantedApps(ProcessTable table) => table.All
        .Where(p => !_isManaged && p.Session == table.Me.Session)
        .Select(p => (App: UnwantedApp(p), p.Pid)).Where(p => p.App is not null)
        .ToLookup(p => p.App!, p => p.Pid);

    string? UnwantedApp(ProcessEntry process) =>
        _facts.PathOf(process) is { } path && StorePackage.OfFile(path) is { } package
        && AppCatalog.RuleFor(package.Name) is { Recommended: true } rule ? rule.Label : null;
}
