using System.Collections.ObjectModel;
using Stellwerk.Common;
using Stellwerk.Core.Running;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Answers the main question first: what runs right now that nobody uses, and one click to stop it.</summary>
/// <param name="stop">Tells about each one as soon as it is done, and about all of them at the end.</param>
public sealed partial class RunningList(
    Func<IReadOnlyCollection<RunningItem>, Action<StopResult>, Task<IReadOnlyList<StopResult>>> stop,
    Func<RunningItem, IReadOnlyList<Fact>> detailsOf, MessageBar messages, ActivityLog log, IDialog dialog) : Observable
{
    static readonly TimeSpan RightAfter = TimeSpan.FromMinutes(2), LongestLook = TimeSpan.FromSeconds(10);

    sealed record Stopped(RunningItem Item, DateTime Time)
    {
        public bool IsWithin(TimeSpan time) => DateTime.UtcNow - Time < time;
    }

    /// <summary>What was stopped here last, by its id.</summary>
    readonly Dictionary<string, Stopped> _stopped = [];
    string _headline = "Looking at what is running…", _summary = "This takes a moment.", _glyph = "";
    string _stopAllText = "", _inUseTitle = "", _othersTitle = "";
    bool _canStopAll, _stopsSeveral;

    public ObservableCollection<RunningRow> Idle { get; } = [];
    public ObservableCollection<RunningRow> InUse { get; } = [];
    /// <summary>Programs Stellwerk does not know.</summary>
    public ObservableCollection<RunningRow> Others { get; } = [];

    /// <summary>How many things run that nobody uses.</summary>
    public int IdleCount => Idle.Count;

    public string Headline { get => _headline; private set => Set(ref _headline, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    /// <summary>"" until the first look is done.</summary>
    public string Glyph { get => _glyph; private set => Set(ref _glyph, value); }

    /// <summary>"" when a button for all of them is not worth it.</summary>
    public string StopAllText { get => _stopAllText; private set => Set(ref _stopAllText, value); }
    public bool CanStopAll { get => _canStopAll; private set => Set(ref _canStopAll, value); }

    /// <summary>"" when the list is empty.</summary>
    public string InUseTitle { get => _inUseTitle; private set => Set(ref _inUseTitle, value); }
    /// <summary>"" when the list is empty.</summary>
    public string OthersTitle { get => _othersTitle; private set => Set(ref _othersTitle, value); }
    /// <summary>What someone has opened stays open when they come back to the page.</summary>
    public bool ShowsInUse { get; set; }
    /// <inheritdoc cref="ShowsInUse"/>
    public bool ShowsOthers { get; set; }

    public void Show(IReadOnlyList<RunningItem> items)
    {
        Merge(Idle, items.Where(i => i.State == RunState.Idle));
        Merge(InUse, items.Where(i => i.State is RunState.InUse or RunState.Fixed));
        Merge(Others, items.Where(i => i.State == RunState.Unknown));
        Summarize();
    }

    public void ShowProblem(string reason) => (Headline, Summary) = ("Could not read what is running", reason);

    public async Task StopAllAsync()
    {
        List<RunningRow> rows = [.. Idle.Where(r => !r.IsStopping)];
        var doubtful = rows.FindAll(r => r.Item.AsksFirst);
        if (doubtful.Count == 0 || await dialog.AskAsync(QuestionAbout(rows.Count, doubtful))) await StopAsync(rows);
    }

    public async Task StopAsync(RunningRow row)
    {
        if (row.Item.State == RunState.Unknown && !await dialog.AskAsync(QuestionAbout(row))) return;
        await StopAsync([row]);
    }

    /// <summary>Updates rows in place, so nothing flickers or jumps under the pointer.</summary>
    void Merge(ObservableCollection<RunningRow> rows, IEnumerable<RunningItem> items)
    {
        var now = items.ToDictionary(i => i.Id);
        foreach (var row in rows.Where(r => !now.ContainsKey(r.Item.Id) && !r.IsStopping).ToList()) rows.Remove(row);
        foreach (var item in now.Values)
        {
            var row = rows.FirstOrDefault(r => r.Item.Id == item.Id);
            if (row is not null && !row.IsStopping) row.Update(item);
            if (row is null && !IsOldNews(item)) rows.Add(NewRow(item));
        }
    }

    /// <summary>A look that began before something was stopped still finds it. What really comes back has a new process.</summary>
    bool IsOldNews(RunningItem item) =>
        _stopped.GetValueOrDefault(item.Id) is { } stopped && stopped.IsWithin(LongestLook)
        && item.Processes.All(p => stopped.Item.Processes.Any(p.Is));

    RunningRow NewRow(RunningItem item)
    {
        var isBack = _stopped.GetValueOrDefault(item.Id)?.IsWithin(RightAfter) == true;
        return new(item, detailsOf) { Note = isBack ? "Something started it again right after you stopped it." : "" };
    }

    void Summarize()
    {
        if (Idle.Count == 0)
        {
            (Headline, Glyph) = ("Nothing to stop", Glyphs.Check);
            Summary = "Everything Stellwerk knows is either stopped or in use.";
        }
        else
        {
            var memory = Idle.Sum(r => r.Item.Memory);
            var gain = memory > 0 ? $" and free {Format.Bytes(memory)}" : "";
            (Headline, Summary) = Idle.Count == 1
                ? ("1 thing is running that nobody uses",
                    $"You can stop it now{gain}. {Idle[0].Item.Back}")
                : ($"{Idle.Count} things are running that nobody uses",
                    $"You can stop them now{gain}. Each one says when it comes back.");
            Glyph = Glyphs.Stop;
        }
        StopAllText = _stopsSeveral ? "Stopping…" : Idle.Count > 1 ? $"Stop all {Idle.Count}" : "";
        CanStopAll = !Idle.Any(r => r.IsStopping);
        InUseTitle = InUse.Count > 0 ? $"In use or left alone ({InUse.Count})" : "";
        OthersTitle = Others.Count > 0 ? $"Other background programs ({Others.Count})" : "";
    }

    static Question QuestionAbout(RunningRow row) => new($"Stop {row.Title}?",
        "Stellwerk does not know this program. If it holds unsaved work, that work is lost.", "Stop",
        [new Entry { Title = row.Title, Detail = row.Item.File!, Icon = row.Icon, Glyph = row.Glyph }]);

    static Question QuestionAbout(int all, IEnumerable<RunningRow> doubtful) => new($"Stop all {all}?",
        "These are among them, and they do not come back by themselves. A game that was started from one of them may be affected.",
        "Stop all", [.. doubtful.Select(r => new Entry { Title = r.Title, Detail = r.Item.Back, Icon = r.Icon, Glyph = r.Glyph })]);

    async Task StopAsync(IReadOnlyList<RunningRow> rows)
    {
        log.Write($"[{DateTime.Now:HH:mm:ss}] Stop {(rows.Count == 1 ? rows[0].Title : rows.Count)}");
        foreach (var row in rows) (row.IsStopping, row.Note) = (true, "");
        if (rows.Count > 1) _stopsSeveral = true;
        Summarize();
        IReadOnlyList<StopResult> results;
        try { results = await stop([.. rows.Select(r => r.Item)], Conclude); }
        finally
        {
            foreach (var row in rows) row.IsStopping = false;
            if (rows.Count > 1) _stopsSeveral = false;
            Summarize();
        }
        messages.Show(Report(results) with { Results = OutcomesOf(rows, results) });

        void Conclude(StopResult result) => this.Conclude(rows.First(r => r.Item.Id == result.Item.Id), result.Problem);
    }

    /// <summary>One of them is done, while others may still be stopping.</summary>
    void Conclude(RunningRow row, string? problem)
    {
        var item = row.Item;
        log.Write($"  {item.Name}: {problem ?? (item.Memory > 0 ? $"stopped, {Format.Bytes(item.Memory)} free again" : "stopped")}");
        row.IsStopping = false;
        if (problem is not null) row.Note = problem;
        else
        {
            _stopped[item.Id] = new(item, DateTime.UtcNow);
            Idle.Remove(row);
            Others.Remove(row);
        }
        Summarize();
    }

    /// <summary>What needs attention first, then what brought most.</summary>
    static IReadOnlyList<Outcome> OutcomesOf(IReadOnlyList<RunningRow> rows, IReadOnlyList<StopResult> results)
    {
        var most = (double)results.Max(r => r.Problem is null ? r.Item.Memory : 0);
        var outcomes =
            from result in results
            let item = result.Item
            let row = rows.First(r => r.Item.Id == item.Id)
            orderby result.Problem is null, item.Memory descending
            select result.Problem is { } problem ? new Outcome(item.Name, row.Glyph, row.Icon, Problem: problem)
                : item.Memory > 0 ? new Outcome(item.Name, row.Glyph, row.Icon, Format.Bytes(item.Memory), item.Memory / most)
                : new Outcome(item.Name, row.Glyph, row.Icon, "stopped");
        return [.. outcomes];
    }

    static Message Report(IReadOnlyList<StopResult> results)
    {
        var stopped = results.Where(r => r.Problem is null).Select(r => r.Item).ToList();
        var failed = results.Count - stopped.Count;
        if (stopped.Count == 0)
            return new(failed == 1 ? $"{results[0].Item.Name} still runs" : "They still run", results[0].Problem!, Tone.Warn);

        var title = stopped.Count == 1 ? $"Stopped {stopped[0].Name}" : $"Stopped {stopped.Count}";
        var memory = stopped.Sum(i => i.Memory);
        var text = memory > 0 ? $"{Format.Bytes(memory)} free again."
            : "That frees hardly any memory, because other services run in the same process.";
        if (failed > 0) return new(title, $"{text} {failed} still {(failed == 1 ? "runs" : "run")}, see the note there.", Tone.Warn);
        return stopped is [var only] && FileToStartAgain(only) is { } file
            ? new(title, text, ActionText: "Start again", Action: () => Launcher.Open(file))
            : new(title, text);
    }

    /// <summary>Only for what people open themselves. The rest comes back when it is needed.</summary>
    static string? FileToStartAgain(RunningItem item) => item.Rule is null or { App: true } ? item.File : null;
}
