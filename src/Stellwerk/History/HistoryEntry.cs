using Stellwerk.Common;
using Stellwerk.Core;
using Stellwerk.Core.Changes;

namespace Stellwerk.History;

/// <summary>Everything that was changed on one day.</summary>
public sealed class HistoryDay(string title, IReadOnlyList<HistoryEntry> entries)
{
    public string Title => title;
    public IReadOnlyList<HistoryEntry> Entries => entries;
}

/// <summary>One change set, as the page shows it.</summary>
public sealed partial class HistoryEntry : Entry
{
    public HistoryEntry(ChangeSet changes, ChangeHistory history)
    {
        Changes = changes;
        Title = changes.Title;
        Detail = Describe(changes);
        Glyph = GlyphOf(changes.Area);
        (State, Tone) = StateOf(changes);
        Lines = [.. changes.Items.Select(Describe)];
        Details = new(() => Lines);
        if (changes.CanUndo && history.Blocker(changes) is { } newer)
            BlockedBy = $"Undo \"{newer.Title}\" from {newer.Time:t} first. It changed the same thing later.";
    }

    public ChangeSet Changes { get; }
    /// <summary>"" when everything went as planned.</summary>
    public string State { get; }
    public Tone Tone { get; }
    /// <summary>What happened to each thing, for the details.</summary>
    public IReadOnlyList<Fact> Lines { get; }

    public bool CanUndo => Changes.CanUndo;
    /// <summary>What has to be undone first, or "".</summary>
    public string BlockedBy { get; } = "";
    public bool IsFree => BlockedBy == "";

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

    static Fact Describe(ChangeItem item)
    {
        var label = Operations.LabelOf(item);
        return item.Status switch
        {
            ItemStatus.Failed => new("", $"{label}: not done. {item.Message}", Tone.Bad),
            ItemStatus.Pending when item.Message is null => new("", $"{label}: interrupted, may be half done", Tone.Warn),
            ItemStatus.Pending => new("", $"{label}: only half done. {item.Message}", Tone.Warn),
            ItemStatus.Undone => new("", $"{label}: undone"),
            _ => new("", item.Message is null ? label : $"{label}. {item.Message}"),
        };
    }
}
