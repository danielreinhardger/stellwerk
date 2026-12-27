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
        var history = journal.Read();
        var changedBack = ServiceReport.ChangedBack(history);
        var rows = new List<Row>();
        foreach (var rule in ServiceCatalog.Default.Trim)
            if (ServiceReport.Find(rule.Name) is { } service) rows.Add(RowOf(rule, service, changedBack.Contains(rule)));
        if (WifiState.Read() is { } wifi)
            rows.Add(RowOf(wifi, NetworkLink.IsCableEnough(NetworkLink.Read()), WifiOperation.WasChangedBack(history, wifi)));
        if (IntelTuning.Find() is { } tuning)
            rows.Add(RowOfTuning(tuning.IsOn, Battery.IsThere, IntelTuningOperation.TurnedOffHere(history)));
        rows.AddRange(ServiceReport.OtherVendors().Select(RowOf));
        foreach (var rule in ServiceCatalog.Default.Keep)
            if (ServiceReport.Find(rule.Name) is { } service) rows.Add(RowOf(rule, service));
        return rows;
    }

    /// <summary>A service that Stellwerk recommends to trim.</summary>
    internal Row RowOf(ServiceRule rule, ServiceInfo service, bool wasChangedBack)
    {
        var isSet = rule.IsMetBy(service.Start);
        return new(isSet ? AlreadySet : wasChangedBack ? ChangedBack : Open)
        {
            Title = service.Display,
            Detail = rule.For is null ? "You lose: " + rule.Lose : $"{rule.For} {rule.Back}",
            Glyph = rule.Glyph is null ? Glyphs.Services : Glyphs.FromCode(rule.Glyph),
            Picture = Icons.For(ServiceReport.PictureOf(rule.Name)),
            State = isSet ? service.Start : $"{service.Start} → {rule.Target}",
            Tone = isSet ? Tone.Good : wasChangedBack ? Tone.Warn : Tone.None,
            Meta = isSet && service.Running ? "Running" : "",
            IsRecommended = !isSet && !isManaged && rule.Recommended,
            Change = isSet ? null : () => ServiceOperation.Plan(rule.Name, rule.Target),
            Details = new(() => details.Of(rule.Name)),
        };
    }

    /// <summary>Only offered where a cable can take its place, and never recommended: only the user knows whether it always will.</summary>
    internal Row RowOf(WifiState wifi, bool hasCable, bool wasChangedBack)
    {
        var isOff = wifi == WifiState.Off;
        var isOffered = !isOff && hasCable;
        return new(isOff ? AlreadySet : !hasCable ? LeftAlone : wasChangedBack ? ChangedBack : Open)
        {
            Title = "Wi-Fi",
            Detail = isOff || hasCable ? "For a PC that always uses a cable. You lose: " + WifiState.Lose
                : "This PC is not connected by cable, so it needs Wi-Fi.",
            Glyph = Glyphs.Wifi,
            State = !isOffered ? wifi.Start
                : wifi.Start == StartType.Disabled ? "Sync task → off"
                : $"{wifi.Start} → {StartType.Disabled}",
            Tone = isOff ? Tone.Good : isOffered && wasChangedBack ? Tone.Warn : Tone.None,
            Change = isOffered ? WifiOperation.Plan : null,
            Details = new(() => details.OfWifi(wifi, hasCable)),
        };
    }

    /// <summary>
    /// Never recommended, because it makes some games faster on some PCs. What something else turned off can be turned on here, because
    /// there is no undo record for it.
    /// </summary>
    internal Row RowOfTuning(bool isOn, bool hasBattery, bool turnedOffHere)
    {
        var canTurnOff = isOn && !hasBattery;
        var canTurnOn = !isOn && !turnedOffHere;
        return new(!isOn ? AlreadySet : hasBattery ? LeftAlone : turnedOffHere ? ChangedBack : Open)
        {
            Title = IntelTuning.Name,
            Detail = isOn && hasBattery ? "This PC has a battery, so it may need this for cooling and for saving power."
                : "For desktop PCs. You lose: " + IntelTuning.Lose,
            Glyph = Glyphs.Cpu,
            State = canTurnOff ? "On → Off" : canTurnOn ? "Off → On" : isOn ? "On" : "Off",
            Tone = !isOn ? Tone.Good : canTurnOff && turnedOffHere ? Tone.Warn : Tone.None,
            Change = canTurnOff || canTurnOn ? () => IntelTuningOperation.Plan(on: canTurnOn) : null,
            Details = new(() => details.OfTuning(isOn, turnedOffHere)),
        };
    }

    /// <summary>A service that is not on the list, so Stellwerk cannot say what someone would lose.</summary>
    internal Row RowOf(ServiceInfo service) => new(OtherVendors)
    {
        Title = service.Display.Replace($" ({service.Name})", ""),
        Detail = $"From {service.Company ?? "an unknown vendor"}. "
            + "As Manual it only starts when a program asks for it. Leave it if it protects, backs up, encrypts or cools this PC.",
        Glyph = Glyphs.Services,
        Picture = Icons.ForFile(WindowsServices.FileOf(service.Name)),
        State = $"{service.Start} → {StartType.Manual}",
        Change = () => ServiceOperation.Plan(service.Name, StartType.Manual),
        Details = new(() => details.Of(service.Name)),
    };

    internal Row RowOf(KeepRule rule, ServiceInfo service) => new(LeftAlone)
    {
        Title = service.Display,
        Detail = rule.Why,
        Glyph = Glyphs.Lock,
        Picture = Icons.For(ServiceReport.PictureOf(rule.Name)),
        State = service.Start,
        Details = new(() => details.Of(rule.Name)),
    };
}
