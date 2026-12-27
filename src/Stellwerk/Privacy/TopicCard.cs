using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Topics;
using Stellwerk.Shell;

namespace Stellwerk.Privacy;

/// <summary>A topic such as telemetry, with how much of it is still on.</summary>
public sealed partial class TopicCard : Entry
{
    readonly Topic _topic;
    IReadOnlyList<TopicPart> _parts = [];
    string _state = "";
    Tone _tone;
    bool _isFree = true;

    public TopicCard(Topic topic)
    {
        _topic = topic;
        Title = topic.Title;
        Detail = topic.What;
        Glyph = Glyphs.FromCode(topic.Glyph);
        Details = new(Facts);
    }

    /// <summary>"" until the first look is done.</summary>
    public string State { get => _state; private set => Set(ref _state, value); }
    public Tone Tone { get => _tone; private set => Set(ref _tone, value); }

    /// <summary>False while something else is being changed.</summary>
    public bool IsFree
    {
        get => _isFree;
        set
        {
            if (Set(ref _isFree, value)) Raise(nameof(CanTurnOff));
        }
    }
    public bool HasMore => Open.Count > 0;
    public bool CanTurnOff => IsFree && HasMore;

    List<TopicPart> Open => [.. _parts.Where(p => !p.IsOff)];

    public void Show(Topic topic, IReadOnlyList<TopicPart> parts)
    {
        if (topic != _topic) throw new ArgumentException("These are the parts of another topic.");
        _parts = parts;
        var off = parts.Count - Open.Count;
        (State, Tone) = off == parts.Count ? ("Off", Tone.Good) : ($"{off} of {parts.Count} off", Tone.None);
        Raise(nameof(HasMore));
        Raise(nameof(CanTurnOff));
        if (Details!.IsOpen) _ = Details.RefreshAsync();
    }

    /// <summary>Everything that is still on, as one change that is undone in one go.</summary>
    public (ChangeSet Set, Question Question) Plan()
    {
        var open = Open;
        var set = new ChangeSet
        {
            Area = "Privacy",
            Title = "Turn off " + InSentence(Title),
            Items = open.ConvertAll(p => p.Plan()),
        };
        var apps = open.Exists(p => p.Kind == PartKind.App) ? "Apps are uninstalled, and undo brings them back without their data. " : "";
        return (set, new(set.Title + "?",
            $"You lose: {_topic.Lose}\n\n{apps}What is part of Windows cannot be uninstalled, so it is switched off. "
            + "Windows asks once for approval. You can undo this under History.",
            "Turn off", open.ConvertAll(LineOf)));
    }

    /// <summary>A name such as OneDrive keeps its capitals.</summary>
    static string InSentence(string title) => title[1..].Any(char.IsUpper) ? title : title.ToLowerInvariant();

    static Entry LineOf(TopicPart part) => new()
    {
        Title = part.Title,
        Glyph = GlyphOf(part.Kind),
        Detail = part.Kind switch
        {
            PartKind.App => "App, will be uninstalled",
            PartKind.Service => $"Service, {part.Now} → Disabled",
            PartKind.Task => "Scheduled task, on → off",
            _ => $"Windows setting, {part.Now}",
        },
    };

    static string GlyphOf(PartKind kind) => kind switch
    {
        PartKind.App => Glyphs.Apps,
        PartKind.Service => Glyphs.Services,
        PartKind.Task => Glyphs.Clock,
        _ => Glyphs.Settings,
    };

    IReadOnlyList<Fact> Facts()
    {
        var facts = new List<Fact> { new("You lose", _topic.Lose) };
        Add("Uninstalls", PartKind.App, p => p.Title);
        Add("Disables", PartKind.Service, p => $"{p.Title} ({p.Now})");
        Add("Stops running", PartKind.Task, p => p.Title);
        Add("Sets", PartKind.Setting, p => $"{p.Title} ({p.Now})");
        var done = _parts.Where(p => p.IsOff).Select(p => p.Title).ToList();
        if (done.Count > 0) facts.Add(new("Already off", string.Join(", ", done)));
        return facts;

        void Add(string label, PartKind kind, Func<TopicPart, string> describe)
        {
            var open = Open.FindAll(p => p.Kind == kind);
            if (open.Count > 0) facts.Add(new(label, string.Join(", ", open.Select(describe))));
        }
    }
}
