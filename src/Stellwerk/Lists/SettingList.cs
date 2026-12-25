using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Settings;
using Stellwerk.Details;

namespace Stellwerk.Lists;

public sealed class SettingList(Journal journal, SettingDetails details, bool isManaged = false) : ListSource
{
    static readonly RowGroup ChangedBack = new("Changed back"), AlreadySet = new("Already set", Folds: true);

    public override string Title => "Windows settings";
    public override string Intro => "A quieter Windows that starts less ahead of time.";
    public override string SearchHint => "Search settings";
    public override string Verb => "Change";
    public override string DialogText => "Windows asks once for approval if one of them is protected. "
        + "The exact old values are saved first, so you can undo this under History.";
    public override string EmptyText => "No settings found.";
    public override IReadOnlyList<RowGroup> Groups { get; } =
        [ChangedBack, .. SettingCatalog.Rules.Select(r => new RowGroup(r.Group)).Distinct(), AlreadySet];

    protected override string TitleOf(IReadOnlyList<Row> rows) => "Change " + Format.Count(rows.Count, "Windows setting");

    public override async Task LoadAsync(IListSink sink)
    {
        if (isManaged) sink.ShowNotice(Managed);
        sink.ShowWaiting("Reading settings…");
        sink.ShowRows("settings", await Task.Run(ReadRows));
    }

    IReadOnlyList<Row> ReadRows()
    {
        var changedBack = SettingCatalog.ChangedBack(journal.Read());
        return [.. SettingCatalog.Rules.Select(rule => RowOf(rule, rule.Matching(), changedBack.Contains(rule), rule.ReplacesPolicy()))];
    }

    /// <param name="matching">How many of its values are as they should be.</param>
    /// <param name="replacesPolicy">Somebody else has decided differently about a part of it.</param>
    internal Row RowOf(SettingRule rule, int matching, bool wasChangedBack, bool replacesPolicy = false)
    {
        var all = rule.Values.Count;
        var isSet = matching == all;
        return new()
        {
            Title = rule.Title,
            Detail = replacesPolicy ? rule.What + " Replaces a policy that something else has set." : rule.What,
            Glyph = Glyphs.FromCode(rule.Glyph),
            Group = isSet ? AlreadySet : wasChangedBack ? ChangedBack : new(rule.Group),
            State = isSet ? "Set" : matching == 0 ? "Not set" : $"{matching} of {all} set",
            Tone = isSet ? Tone.Good : wasChangedBack ? Tone.Warn : Tone.None,
            IsRecommended = !isSet && !isManaged && !replacesPolicy && rule.Recommended,
            Change = isSet ? null : () => SettingOperation.Plan(rule),
            Details = new(() => details.Of(rule)),
        };
    }
}
