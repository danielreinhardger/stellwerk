namespace Stellwerk.Core.Changes;

/// <summary>What became of one thing, in words for the user.</summary>
/// <param name="InShort">Its new state in a word or two, such as "disabled". "" when there is nothing short to say.</param>
/// <param name="Problem">Why it did not work, or "".</param>
/// <param name="Note">What to know although it worked, or "".</param>
/// <param name="Weight">To compare results that count something. 0 for all others.</param>
public sealed record ItemResult(string Name, string InShort = "", string Problem = "", string Note = "", double Weight = 0);
