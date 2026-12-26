using Stellwerk.Common;

namespace Stellwerk.Home;

/// <summary>What a tile says right now.</summary>
/// <param name="Share">Drawn as a bar, 0 to 1. Zero = no bar.</param>
/// <param name="Caption">The heading of the lower half.</param>
/// <param name="After">The value in the lower half.</param>
/// <param name="State">A small label next to it, or "".</param>
public sealed record TileContent(string Value = "–", string Unit = "", double Share = 0, string Caption = "After optimizing",
    string After = "–", string State = "", Tone Tone = Tone.Good)
{
    // "internal", because the compiler for pages wants to be able to set whatever is public.
    public string Value { get; internal init; } = Value;
    public string Unit { get; internal init; } = Unit;
    public double Share { get; internal init; } = Share;
    public string Caption { get; internal init; } = Caption;
    public string After { get; internal init; } = After;
    public string State { get; internal init; } = State;
    public Tone Tone { get; internal init; } = Tone;
    public bool HasShare => Share > 0;
}

/// <summary>One number of the dashboard. The lower half tells what it will be after everything recommended is done.</summary>
public sealed partial class Tile(string label, string glyph, string hint) : Observable
{
    TileContent _content = new();

    public string Label => label;
    public string Glyph => glyph;
    public string Hint => hint;
    public TileContent Content { get => _content; set => Set(ref _content, value); }
}
