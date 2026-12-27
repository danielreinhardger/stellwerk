using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Shell;

namespace Stellwerk.Privacy;

/// <summary>Turns off whole topics, shows what noid-privacy has set up, and lets it set up more.</summary>
public sealed partial class PrivacyModel : Observable, IPage
{
    const string NotChecked = "Not checked yet, so all switches below are off. The check reads about 700 settings and changes none. "
        + "Windows asks for approval.";
    readonly Func<Task<string>> _download;
    readonly Func<NoidCheck?> _lastCheck;
    readonly Worker _worker;
    readonly ActivityLog _log;
    NoidCheck? _check;
    string _protection = NotChecked, _privacyLevel = Noid.RecommendedMode, _dnsProvider = Noid.KeepDns;

    public PrivacyModel(string cacheFolder, Worker worker, ActivityLog log, bool isManaged = false)
        : this(() => Task.Run(() => Noid.Release.Download(cacheFolder)), Noid.LastCheck, Noid.OtherCopies(), new(worker), worker, log) =>
        IsManaged = isManaged;

    /// <param name="download">Gets the release and returns where the checked file is.</param>
    /// <param name="lastCheck">Reads what was in place last.</param>
    internal PrivacyModel(Func<Task<string>> download, Func<NoidCheck?> lastCheck, IReadOnlyList<NoidCopy> otherCopies, TopicList topics,
        Worker worker, ActivityLog log)
    {
        (_download, _lastCheck, Topics, _worker, _log) = (download, lastCheck, topics, worker, log);
        OtherCopies = string.Join("\n", otherCopies.Select(Describe));
        foreach (var module in Modules) module.PropertyChanged += (_, _) => Raise(nameof(CanStart));
        worker.PropertyChanged += (_, _) =>
        {
            Raise(nameof(CanCheck));
            Raise(nameof(CanStart));
        };
    }

    public TopicList Topics { get; }
    public IReadOnlyList<PrivacyModule> Modules { get; } = [.. Noid.Modules.Select(module => new PrivacyModule(module))];

    public string PrivacyLevel { get => _privacyLevel; set => Choose(ref _privacyLevel, value, nameof(PrivacyLevel)); }
    public string DnsProvider { get => _dnsProvider; set => Choose(ref _dnsProvider, value, nameof(DnsProvider)); }

    /// <summary>What the last check found, and when.</summary>
    public string Protection { get => _protection; private set => Set(ref _protection, value); }
    /// <summary>One line for each copy of noid-privacy that the user runs by hand.</summary>
    public string OtherCopies { get; }

    /// <summary>A company or school manages this PC, so its rules and these could get in each other's way.</summary>
    public bool IsManaged { get; }

    public bool CanCheck => _worker.IsIdle;
    /// <summary>Preview and apply need something to do.</summary>
    public bool CanStart => _worker.IsIdle && Modules.Any(IsToDo);

    public async Task LoadAsync()
    {
        ShowCheck(await Task.Run(_lastCheck));
        await Topics.RefreshAsync();
    }

    public async Task CheckAsync()
    {
        if (await PlanAsync(NoidMode.Verify, "Check current protection", ToDo()) is not { } check) return;
        await _worker.ApplyAsync(check);
        await LoadAsync();
    }

    public async Task PreviewAsync()
    {
        if (await PlanAsync(NoidMode.Preview, "noid-privacy preview", ToDo()) is { } preview) await _worker.ApplyAsync(preview);
    }

    public async Task ApplyAsync()
    {
        var selected = ToDo();
        if (await PlanAsync(NoidMode.Apply, "Apply noid-privacy", selected) is not { } changes) return;
        var question = new Question(changes.Title + "?", Consequences(selected), "Apply", selected);
        if (await _worker.ReviewAndApplyAsync(changes, question)) await LoadAsync();
    }

    /// <summary>Does nothing for a check that is on the page already, so what the user has switched since then stays.</summary>
    void ShowCheck(NoidCheck? check)
    {
        if (check?.Time == _check?.Time) return;
        _check = check;
        foreach (var module in Modules) module.Show(check?.Of(module.Id));
        if (IsSetUp(Noid.Privacy) && Noid.PrivacyModes.Contains(check!.PrivacyLevel)) PrivacyLevel = check.PrivacyLevel!;
        if (IsSetUp(Noid.EncryptedDns)) DnsProvider = Noid.KeepDns;
        Protection = check is null ? NotChecked : $"{check.Summary} Checked on {check.Time.ToLocalTime():d MMMM 'at' HH:mm}.";
        Raise(nameof(CanStart));
    }

    bool IsSetUp(string part) => _check?.Of(part) is { IsSetUp: true };

    /// <summary>What is on but not completely in place, or should now be set in another way.</summary>
    List<PrivacyModule> ToDo() => [.. Modules.Where(IsToDo)];

    bool IsToDo(PrivacyModule module) => module.IsSelected && (module.CanSwitch || module.Id switch
    {
        Noid.Privacy => PrivacyLevel != _check?.PrivacyLevel,
        Noid.EncryptedDns => DnsProvider != Noid.KeepDns,
        _ => false,
    });

    /// <summary>A box without a choice, as while a page opens, says nothing.</summary>
    void Choose(ref string chosen, string? choice, string property)
    {
        if (choice is not null && Set(ref chosen, choice, property)) Raise(nameof(CanStart));
    }

    /// <summary>Gets the release first. Null when that did not work, which the user has been told by then.</summary>
    async Task<ChangeSet?> PlanAsync(NoidMode mode, string title, IReadOnlyList<PrivacyModule> selected)
    {
        var choices = new NoidChoices([.. selected.Select(module => module.Id)], DnsProvider, PrivacyLevel);
        ChangeSet? plan = null;
        await _worker.DoAsync("Getting noid-privacy", async () =>
        {
            var zip = await _download();
            plan = new()
            {
                Area = "Privacy",
                Title = title,
                Journaled = mode == NoidMode.Apply,
                Items = [NoidOperation.Plan(mode, choices, zip)],
            };
            _log.Write($"noid-privacy {Noid.Release.Tag} is ready and its checksum matches.");
            return null;
        });
        return plan;
    }

    static string Consequences(IReadOnlyList<PrivacyModule> selected)
    {
        var recall = selected.Any(module => module.Id == Noid.AntiAI) ? " Deleted Recall snapshots cannot be brought back." : "";
        return "Windows asks for approval. This can take several minutes and may need a restart. "
            + "Apps, games or network shares can behave differently afterwards. Undo is under History." + recall;
    }

    static string Describe(NoidCopy copy) =>
        $"You also have noid-privacy {copy.Version} in {copy.Folder} with {copy.Sessions} backup sessions. "
        + "Keep that folder: only it can undo what it changed.";
}
