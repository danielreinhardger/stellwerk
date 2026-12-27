using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Shell;

namespace Stellwerk.Privacy;

/// <summary>Turns off whole topics, and chooses what noid-privacy should protect and runs it.</summary>
public sealed partial class PrivacyModel : Observable, IPage
{
    readonly Func<Task<string>> _download;
    readonly Worker _worker;
    readonly ActivityLog _log;
    string _protection = "Not checked yet. The check reads about 700 settings and changes none. Windows asks for approval.";

    public PrivacyModel(string cacheFolder, Worker worker, ActivityLog log, bool isManaged = false)
        : this(() => Task.Run(() => Noid.Release.Download(cacheFolder)), Noid.OtherCopies(), new(worker), worker, log) =>
        IsManaged = isManaged;

    /// <param name="download">Gets the release and returns where the checked file is.</param>
    internal PrivacyModel(Func<Task<string>> download, IReadOnlyList<NoidCopy> otherCopies, TopicList topics, Worker worker,
        ActivityLog log)
    {
        (_download, Topics, _worker, _log) = (download, topics, worker, log);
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
    public string PrivacyLevel { get; set; } = Noid.RecommendedMode;
    public string DnsProvider { get; set; } = Noid.KeepDns;

    /// <summary>What the last check found.</summary>
    public string Protection { get => _protection; private set => Set(ref _protection, value); }
    /// <summary>One line for each copy of noid-privacy that the user runs by hand.</summary>
    public string OtherCopies { get; }

    /// <summary>A company or school manages this PC, so its rules and these could get in each other's way.</summary>
    public bool IsManaged { get; }

    public bool CanCheck => _worker.IsIdle;
    /// <summary>Preview and apply need something to do.</summary>
    public bool CanStart => _worker.IsIdle && Modules.Any(module => module.IsSelected);

    /// <summary>What noid-privacy offers is known from the start.</summary>
    public Task LoadAsync() => Topics.RefreshAsync();

    public async Task CheckAsync()
    {
        if (await PlanAsync(NoidMode.Verify, "Check current protection", Selected()) is not { } check) return;
        await _worker.ApplyAsync(check);
        if (NoidOperation.VerifiedSummary(check.Items[0]) is { } summary)
            Protection = summary + " \"Not in place\" includes settings you never asked for.";
    }

    public async Task PreviewAsync()
    {
        if (await PlanAsync(NoidMode.Preview, "noid-privacy preview", Selected()) is { } preview) await _worker.ApplyAsync(preview);
    }

    public async Task ApplyAsync()
    {
        var selected = Selected();
        if (await PlanAsync(NoidMode.Apply, "Apply noid-privacy", selected) is not { } changes) return;
        await _worker.ReviewAndApplyAsync(changes, new(changes.Title + "?", Consequences(selected), "Apply", selected));
    }

    List<PrivacyModule> Selected() => [.. Modules.Where(module => module.IsSelected)];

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
