using Stellwerk.Common;
using Stellwerk.Core.Privacy;

namespace Stellwerk.Privacy;

/// <summary>One part of noid-privacy. Its switch shows whether it is set up, and turns on what is not.</summary>
public sealed partial class PrivacyModule : Entry
{
    const string Robot = "\uE99A", Server = "\uE968", ShieldWithMark = "\uE730", SolidShield = "\uE83D", Wrench = "\uE90F";
    const int MostNames = 12;
    NoidPartCheck? _found;
    string _state = "";
    Tone _tone;
    bool _isSelected, _canSwitch = true;

    public PrivacyModule(NoidModule module)
    {
        Id = module.Id;
        Title = module.Title;
        Detail = module.What;
        Glyph = GlyphOf(module.Id);
        Details = new(Facts);
    }

    public string Id { get; }

    /// <summary>"" as long as nobody has checked.</summary>
    public string State { get => _state; private set => Set(ref _state, value); }
    public Tone Tone { get => _tone; private set => Set(ref _tone, value); }

    /// <summary>It is set up or should be.</summary>
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    /// <summary>False when all of it is in place: there is nothing left to apply, and only undo takes it back.</summary>
    public bool CanSwitch { get => _canSwitch; private set => Set(ref _canSwitch, value); }

    /// <param name="found">Null when it is not known.</param>
    public void Show(NoidPartCheck? found)
    {
        _found = found;
        State = found is null ? "" : char.ToUpperInvariant(found.State[0]) + found.State[1..];
        Tone = found switch
        {
            { IsComplete: true } => Tone.Good,
            { IsSetUp: true } => Tone.Warn,
            _ => Tone.None,
        };
        IsSelected = found is { IsSetUp: true };
        CanSwitch = found is not { IsComplete: true };
        if (Details!.IsOpen) _ = Details.RefreshAsync();
    }

    IReadOnlyList<Fact> Facts()
    {
        if (_found is not { } found) return [new("In place", "Not known yet. \"Check now\" finds out.")];
        var facts = new List<Fact> { new("In place", $"{found.InPlace} of {found.Wanted} settings") };
        if (found.IsComplete) facts.Add(new("Turn off", "Only by undoing the run that set it up. Those of Stellwerk are under History."));
        if (found.Different.Count > 0) facts.Add(new("Set differently", NamesOf(found.Different)));
        if (found.Unknown > 0)
            facts.Add(new("Not known", $"{found.Unknown} settings. Some can only be checked after noid-privacy has applied this part."));
        return facts;
    }

    static string NamesOf(IReadOnlyList<string> settings)
    {
        var more = settings.Count - MostNames;
        return string.Join("\n", settings.Take(MostNames)) + (more > 0 ? $"\nand {more} more" : "");
    }

    static string GlyphOf(string module) => module switch
    {
        Noid.Privacy => Glyphs.Lock,
        Noid.AntiAI => Robot,
        "EdgeHardening" => Glyphs.Globe,
        Noid.EncryptedDns => Server,
        "ASR" => ShieldWithMark,
        "SecurityBaseline" => SolidShield,
        _ => Wrench,
    };
}
