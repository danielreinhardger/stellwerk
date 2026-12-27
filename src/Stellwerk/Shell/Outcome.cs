using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>What became of one thing, as a line in the details of a message.</summary>
/// <param name="Icon">Null when there is only a symbol.</param>
/// <param name="Amount">What it brought, for the right side.</param>
/// <param name="Weight">How much that is, to compare it with the others. 0 when it cannot be compared.</param>
/// <param name="Problem">Why it did not work, or "".</param>
/// <param name="Note">What to know although it worked, or "".</param>
public sealed record Outcome(string Name, string Glyph, Picture? Icon, string Amount = "", double Weight = 0, string Problem = "",
    string Note = "")
{
    // The compiler for pages wants to be able to set whatever has a public "init".
    public string Name { get; } = Name;
    public string Glyph { get; } = Glyph;
    public Picture? Icon { get; } = Icon;
    public string Amount { get; } = Amount;
    public double Weight { get; } = Weight;
    /// <summary>The length of its bar, 0 to 1. <see cref="OutcomeList.Arrange"/> knows the others and sets it.</summary>
    public double Share { get; internal init; }
    public string Problem { get; } = Problem;
    public string Note { get; } = Note;
}
