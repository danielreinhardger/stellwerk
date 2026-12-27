using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>What became of one thing, as a line in the details of a message.</summary>
/// <param name="Icon">Null when there is only a symbol.</param>
/// <param name="Amount">What it brought, for the right side.</param>
/// <param name="Share">How much that is compared with the largest, 0 to 1.</param>
/// <param name="Problem">Why it did not work, or "".</param>
public sealed record Outcome(string Name, string Glyph, Picture? Icon, string Amount = "", double Share = 0, string Problem = "")
{
    // The compiler for pages wants to be able to set whatever has a public "init".
    public string Name { get; } = Name;
    public string Glyph { get; } = Glyph;
    public Picture? Icon { get; } = Icon;
    public string Amount { get; } = Amount;
    public double Share { get; } = Share;
    public string Problem { get; } = Problem;
}
