using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;
using Stellwerk.Details;

namespace Stellwerk.Lists;

public sealed class ServiceList(Journal journal, ServiceDetails details, bool isManaged = false) : ListSource
{
    static readonly RowGroup ChangedBack = new("Changed back"), Open = new("Can be trimmed");
    static readonly RowGroup OtherVendors = new("Other vendors, starting with Windows");
    static readonly RowGroup AlreadySet = new("Already set", Folds: true), LeftAlone = new("Left alone on purpose", Folds: true);

    public override string Title => "Services";
    public override string Intro => "Decide how services start: only when needed, or not at all.";
    public override string SearchHint => "Search services";
    public override string Verb => "Change";
    public override string DialogText =>
        "Windows asks once for approval. What is set to Manual or Disabled is also stopped now. "
        + "The old settings are saved first, so you can undo this under History.";
    public override string EmptyText => "No matching services found.";
    public override IReadOnlyList<RowGroup> Groups { get; } = [ChangedBack, Open, OtherVendors, AlreadySet, LeftAlone];

    protected override string TitleOf(IReadOnlyList<Row> rows) => "Change " + Format.Count(rows.Count, "service");

    public override async Task LoadAsync(IListSink sink)
    {
        if (isManaged) sink.ShowNotice(Managed);
        sink.ShowWaiting("Reading services…");
        sink.ShowRows("services", await Task.Run(ReadRows));
    }

    IReadOnlyList<Row> ReadRows()
    {
        var changedBack = ServiceReport.ChangedBack(journal.Read());
        var rows = new List<Row>();
        foreach (var rule in ServiceCatalog.Default.Trim)
            if (ServiceReport.Find(rule.Name) is { } service) rows.Add(RowOf(rule, service, changedBack.Contains(rule)));
        rows.AddRange(ServiceReport.OtherVendors().Select(RowOf));
        foreach (var rule in ServiceCatalog.Default.Keep)
            if (ServiceReport.Find(rule.Name) is { } service) rows.Add(RowOf(rule, service));
        return rows;
    }

    /// <summary>A service that Stellwerk recommends to trim.</summary>
    internal Row RowOf(ServiceRule rule, ServiceInfo service, bool wasChangedBack)
    {
        var isSet = service.Start == rule.Target;
        return new()
        {
            Title = service.Display,
            Detail = rule.For is null ? "You lose: " + rule.Lose : $"{rule.For} {rule.Back}",
            Glyph = rule.Glyph is null ? Glyphs.Services : Glyphs.FromCode(rule.Glyph),
            Picture = Icons.For(ServiceReport.PictureOf(rule.Name)),
            Group = isSet ? AlreadySet : wasChangedBack ? ChangedBack : Open,
            State = isSet ? service.Start : $"{service.Start} → {rule.Target}",
            Tone = isSet ? Tone.Good : wasChangedBack ? Tone.Warn : Tone.None,
            Meta = isSet && service.Running ? "Running" : "",
            IsRecommended = !isSet && !isManaged && rule.Recommended,
            Change = isSet ? null : () => ServiceOperation.Plan(rule.Name, rule.Target),
            Details = new(() => details.Of(rule.Name)),
        };
    }

    /// <summary>A service that is not on the list, so Stellwerk cannot say what someone would lose.</summary>
    internal Row RowOf(ServiceInfo service) => new()
    {
        Title = service.Display.Replace($" ({service.Name})", ""),
        Detail = $"From {service.Company ?? "an unknown vendor"}. "
            + "As Manual it only starts when a program asks for it. Leave it if it protects, backs up, encrypts or cools this PC.",
        Glyph = Glyphs.Services,
        Picture = Icons.ForFile(WindowsServices.FileOf(service.Name)),
        Group = OtherVendors,
        State = $"{service.Start} → {StartType.Manual}",
        Change = () => ServiceOperation.Plan(service.Name, StartType.Manual),
        Details = new(() => details.Of(service.Name)),
    };

    internal Row RowOf(KeepRule rule, ServiceInfo service) => new()
    {
        Title = service.Display,
        Detail = rule.Why,
        Glyph = Glyphs.Lock,
        Picture = Icons.For(ServiceReport.PictureOf(rule.Name)),
        Group = LeftAlone,
        State = service.Start,
        Details = new(() => details.Of(rule.Name)),
    };
}
