using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Topics;

namespace Stellwerk.Shell;

/// <summary>Turns what became of things into the lines of a message.</summary>
static class OutcomeList
{
    /// <summary>What did not work comes first, because it needs attention, then what weighs most. Bars compare with the heaviest.</summary>
    public static IReadOnlyList<Outcome> Arrange(IEnumerable<Outcome> outcomes)
    {
        var all = outcomes.ToList();
        var most = all.Select(o => o.Weight).DefaultIfEmpty().Max();
        return
        [
            .. from outcome in all
               orderby outcome.Problem == "", outcome.Weight descending
               select outcome with { Share = most > 0 ? outcome.Weight / most : 0 },
        ];
    }

    public static IReadOnlyList<Outcome> Of(IEnumerable<BatchStep> steps, Engine engine, Direction direction) =>
        Arrange(steps.SelectMany(step => Of(step, engine.ResultsOf(step.Item, direction))));

    /// <summary>One result looks like the thing in the question did. Several are parts of it that nobody has seen yet.</summary>
    static IEnumerable<Outcome> Of(BatchStep step, IReadOnlyList<ItemResult> results)
    {
        var shown = results.Count == 1 ? step.Shown : null;
        return results.Select(result => new Outcome(shown?.Title ?? result.Name, shown?.Glyph ?? GlyphOf(step.Item.Op), shown?.Icon,
            result.InShort, result.Weight, result.Problem, result.Note));
    }

    static string GlyphOf(string operation) => operation switch
    {
        StoreAppOperation.Id or WingetOperation.Id => Glyphs.Apps,
        SettingOperation.Id => Glyphs.Settings,
        TaskOperation.Id => Glyphs.Clock,
        NoidOperation.Id => Glyphs.Privacy,
        _ => Glyphs.Services,
    };
}
