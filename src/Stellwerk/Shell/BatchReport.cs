using Stellwerk.Common;
using Stellwerk.Core.Changes;

namespace Stellwerk.Shell;

/// <summary>The message at the end of a batch: what was done, what was not and why, and every single result below.</summary>
/// <param name="planned">How many changes there were, before anyone ended it early.</param>
sealed class BatchReport(ChangeSet set, int planned, IReadOnlyList<Outcome> results)
{
    const string ManyReasons = "The list says why.";

    static readonly (string Now, string Past)[] Verbs =
    [
        ("Change", "Changed"), ("Uninstall", "Uninstalled"), ("Update", "Updated"), ("Turn off", "Turned off"), ("Turn on", "Turned on"),
        ("Apply", "Applied"), ("Check", "Checked"),
    ];

    readonly List<Outcome> _problems = [.. results.Where(r => r.Problem != "")];

    bool NothingWorked => _problems.Count > 0 && _problems.Count == results.Count;
    string Exception => _problems.Count == 0 ? "" : $", but {_problems.Count} of {results.Count} did not work";
    Tone Tone => _problems.Count == 0 ? Tone.Good : Tone.Warn;

    /// <summary>One reason for all is told right away. Otherwise each has its own in the list.</summary>
    string Reason => _problems.Select(p => p.Problem).Distinct().ToList() is [var single] ? single : ManyReasons;

    /// <summary>What to know although it worked. More than two would be too much to read here.</summary>
    string Notes => string.Join(" ", set.Items.Select(i => i.Message).OfType<string>().Distinct().Take(2));

    /// <param name="undo">What the button for undo does.</param>
    public Message AfterApply(Action undo)
    {
        if (set.Items.Count < planned) return AfterStop();
        if (NothingWorked) return new($"{set.Title} did not work", Reason, Tone.Bad, Results: results);
        var canUndo = set.Journaled && set.CanUndo;
        var text = _problems.Count > 0 ? Reason
            : Notes != "" ? Notes
            : canUndo ? "You can undo this under History."
            : "";
        return new(InThePast(set.Title) + Exception, text, Tone, canUndo ? "Undo" : "", canUndo ? undo : null, results);
    }

    Message AfterStop() => new($"Stopped after {set.Items.Count} of {planned}",
        (_problems.Count > 0 ? $"{_problems.Count} did not work. " : "") + "The rest was left as it was.", Tone.Warn, Results: results);

    public Message AfterUndo() => NothingWorked
        ? new($"Undo: {set.Title} did not work", Reason, Tone.Bad, Results: results)
        : new($"Undone: {set.Title}{Exception}", _problems.Count > 0 ? Reason : Notes, Tone, Results: results);

    /// <summary>"Changed 4 services" for "Change 4 services".</summary>
    internal static string InThePast(string title)
    {
        foreach (var (now, past) in Verbs)
            if (title.StartsWith(now + " ", StringComparison.Ordinal)) return past + title[now.Length..];
        return "Done: " + title;
    }
}
