using Stellwerk.Common;
using Stellwerk.Core;
using Stellwerk.Core.Changes;

namespace Stellwerk.History;

/// <summary>Everything that was changed on one day.</summary>
public sealed record HistoryDay(string Title, IReadOnlyList<HistoryEntry> Entries);

/// <summary>What happened to one thing.</summary>
public sealed record HistoryLine(string Text, Tone Tone = Tone.None);

/// <summary>One change set, as the page shows it.</summary>
public sealed class HistoryEntry : Entry
{
    bool _isOpen;

    public HistoryEntry(ChangeSet changes, ChangeHistory history)
    {
        Changes = changes;
        Title = changes.Title;
        Detail = Describe(changes);
        Glyph = GlyphOf(changes.Area);
        (State, Tone) = StateOf(changes);
        Lines = [.. changes.Items.Select(Describe)];
        if (changes.CanUndo && history.Blocker(changes) is { } newer)
            BlockedBy = $"Undo \"{newer.Title}\" from {newer.Time:t} first. It changed the same thing later.";
    }

    public ChangeSet Changes { get; }
    /// <summary>"" when everything went as planned.</summary>
    public string State { get; }
    public Tone Tone { get; }
    public IReadOnlyList<HistoryLine> Lines { get; }
    /// <summary>Whether the lines are shown.</summary>
    public bool IsOpen { get => _isOpen; set => Set(ref _isOpen, value); }

    public bool CanUndo => Changes.CanUndo;
    /// <summary>What has to be undone first, or null.</summary>
    public string? BlockedBy { get; }
    public bool IsFree => BlockedBy is null;

    static string Describe(ChangeSet changes)
    {
        var undone = changes.Undone is { } time ? $"  ·  undone {time:g}" : "";
        return $"{changes.Time:t}  ·  {Format.Count(changes.Items.Count, "change")}{undone}";
    }

    static string GlyphOf(string area) => area switch
    {
        "Apps" => Glyphs.Apps,
        "Updates" => Glyphs.Updates,
        "Privacy" => Glyphs.Privacy,
        "Windows settings" => Glyphs.Settings,
        _ => Glyphs.Services,
    };

    static (string State, Tone Tone) StateOf(ChangeSet changes)
    {
        if (changes.Undone is not null) return ("Undone", Tone.None);
        var failed = changes.Items.Count(i => i.Status == ItemStatus.Failed);
        if (failed == changes.Items.Count) return ("Not done", Tone.Bad);
        if (failed > 0) return ($"{failed} not done", Tone.Warn);
        return changes.Items.Exists(i => i.Status == ItemStatus.Pending) ? ("Interrupted", Tone.Warn) : ("", Tone.None);
    }

    static HistoryLine Describe(ChangeItem item)
    {
        var label = Operations.LabelOf(item);
        return item.Status switch
        {
            ItemStatus.Failed => new($"{label}: not done. {item.Message}", Tone.Bad),
            ItemStatus.Pending when item.Message is null => new($"{label}: interrupted, may be half done", Tone.Warn),
            ItemStatus.Pending => new($"{label}: only half done. {item.Message}", Tone.Warn),
            ItemStatus.Undone => new($"{label}: undone"),
            _ => new(item.Message is null ? label : $"{label}. {item.Message}"),
        };
    }
}
