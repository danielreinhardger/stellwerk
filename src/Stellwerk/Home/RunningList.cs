using System.Collections.ObjectModel;
using Stellwerk.Common;
using Stellwerk.Core.Running;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Answers the main question first: what runs right now that nobody uses, and one click to stop it.</summary>
public sealed class RunningList(Func<IReadOnlyCollection<RunningItem>, Task<IReadOnlyList<StopResult>>> stop,
    Func<RunningItem, IReadOnlyList<Fact>> detailsOf, MessageBar messages, IDialog dialog) : Observable
{
    static readonly TimeSpan RightAfter = TimeSpan.FromMinutes(2), FadeOut = TimeSpan.FromMilliseconds(200);
    static readonly TimeSpan LongestLook = TimeSpan.FromSeconds(10);

    sealed record Stopped(RunningItem Item, DateTime Time)
    {
        public bool IsWithin(TimeSpan time) => DateTime.UtcNow - Time < time;
    }

    /// <summary>What was stopped here last, by its id.</summary>
    readonly Dictionary<string, Stopped> _stopped = [];
    string _headline = "Looking at what is running…", _summary = "This takes a moment.", _glyph = "";
    string _stopAllText = "", _inUseTitle = "", _othersTitle = "";
    bool _canStopAll;

    public ObservableCollection<RunningRow> Idle { get; } = [];
    public ObservableCollection<RunningRow> InUse { get; } = [];
    /// <summary>Programs Stellwerk does not know.</summary>
    public ObservableCollection<RunningRow> Others { get; } = [];

    /// <summary>How many things run that nobody uses.</summary>
    public int IdleCount => Idle.Count(r => !r.IsGone);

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
        List<RunningRow> rows = [.. Idle.Where(r => !r.IsStopping && !r.IsGone)];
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
        foreach (var row in rows.Where(r => !now.ContainsKey(r.Item.Id) && !r.IsStopping && !r.IsGone).ToList()) rows.Remove(row);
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
        var idle = Idle.Where(r => !r.IsGone).ToList();
        if (idle.Count == 0)
        {
            (Headline, Glyph) = ("Nothing to stop", Glyphs.Check);
            Summary = "Everything Stellwerk knows is either stopped or in use.";
        }
        else
        {
            var memory = Format.Bytes(idle.Sum(r => r.Item.Memory));
            (Headline, Summary) = idle.Count == 1
                ? ("1 thing is running that nobody uses",
                    $"You can stop it now and free {memory}. {idle[0].Item.Back}")
                : ($"{idle.Count} things are running that nobody uses",
                    $"You can stop them now and free {memory}. Each one says when it comes back.");
            Glyph = Glyphs.Stop;
        }
        StopAllText = idle.Count > 1 ? $"Stop all {idle.Count}" : "";
        CanStopAll = !idle.Exists(r => r.IsStopping);
        InUseTitle = InUse.Count > 0 ? $"In use right now ({InUse.Count})" : "";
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
        foreach (var row in rows) (row.IsStopping, row.Note) = (true, "");
        CanStopAll = false;
        IReadOnlyList<StopResult> results;
        try { results = await stop([.. rows.Select(r => r.Item)]); }
        finally
        {
            foreach (var row in rows) row.IsStopping = false;
        }
        await RemoveStoppedAsync(rows, results);
        Summarize();
        messages.Show(Report(results));
    }

    async Task RemoveStoppedAsync(IReadOnlyList<RunningRow> rows, IReadOnlyList<StopResult> results)
    {
        var problems = results.ToDictionary(r => r.Item.Id, r => r.Problem);
        var gone = new List<RunningRow>();
        foreach (var row in rows)
        {
            if (problems[row.Item.Id] is { } problem)
            {
                row.Note = problem;
                continue;
            }
            _stopped[row.Item.Id] = new(row.Item, DateTime.UtcNow);
            row.IsGone = true;
            gone.Add(row);
        }
        if (gone.Count > 0 && Motion.IsOn) await Task.Delay(FadeOut);
        foreach (var row in gone)
        {
            Idle.Remove(row);
            Others.Remove(row);
        }
    }

    static Message Report(IReadOnlyList<StopResult> results)
    {
        var stopped = results.Where(r => r.Problem is null).Select(r => r.Item).ToList();
        var failed = results.Count - stopped.Count;
        if (stopped.Count == 0)
            return new(failed == 1 ? $"{results[0].Item.Name} still runs" : "They still run", results[0].Problem!, Tone.Warn);

        var title = stopped.Count == 1 ? $"Stopped {stopped[0].Name}" : $"Stopped {stopped.Count}";
        var text = $"{Format.Bytes(stopped.Sum(i => i.Memory))} free again.";
        if (failed > 0) return new(title, $"{text} {failed} still {(failed == 1 ? "runs" : "run")}, see the note there.", Tone.Warn);
        return stopped is [var only] && FileToStartAgain(only) is { } file
            ? new(title, text, ActionText: "Start again", Action: () => Launcher.Open(file))
            : new(title, text);
    }

    /// <summary>Only for what people open themselves. The rest comes back when it is needed.</summary>
    static string? FileToStartAgain(RunningItem item) => item.Rule is null or { App: true } ? item.File : null;
}
