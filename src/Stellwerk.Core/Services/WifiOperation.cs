using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>
/// Turns off what Windows keeps ready for Wi-Fi. <see cref="ServiceOperation"/> never does that, because most laptops would be offline.
/// This one looks for a cable first. Target = the service. Before/After = a <see cref="WifiState"/>.
/// </summary>
/// <param name="hasCable">Asks Windows, unless a test hands in something else.</param>
public sealed class WifiOperation(Func<bool>? hasCable = null) : Operation
{
    public const string Id = "wifi";
    static readonly string Off = WifiState.Off.ToString();

    readonly Func<bool> _hasCable = hasCable ?? (() => NetworkLink.IsCableEnough(NetworkLink.Read()));

    public static ChangeItem Plan() =>
        new() { Op = Id, Target = WifiState.Service, After = Off, Label = LabelOf(WifiState.Read()?.ToString(), Off) };

    static string LabelOf(string? from, string? to) => $"Wi-Fi: {from} → {to}";

    /// <param name="now">Null when this Windows has no Wi-Fi.</param>
    public static bool WasChangedBack(ChangeHistory history, WifiState? now) =>
        now is not null && now != WifiState.Off && history.InForce(Id).Count > 0;

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => true;
    public override string? Read(ChangeItem item) => WifiState.Read()?.ToString();
    public override string LabelOf(ChangeItem item) => LabelOf(item.Before, item.After);

    protected override string InShort(ChangeItem item, Direction direction) => StateAfter(item, direction) == Off ? "off" : "on";

    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        base.Prepare(items);
        foreach (var item in items) WhatRan.Note(item, withDependents: true);
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        Check(item, item.After == Off);
        if (!_hasCable())
            throw new InvalidOperationException("This PC is not connected by cable, so Wi-Fi stays on.");
        WifiState.Off.Set();
        if (WifiState.Read() != WifiState.Off) throw new InvalidOperationException("Windows did not accept every part of it.");
        if (!WindowsServices.Stop(WifiState.Service)) item.Message = "Wi-Fi is still running. It stays off after the next restart.";
    }

    /// <summary>Works without a network as well, which matters to whoever has unplugged the cable.</summary>
    public override void Undo(ChangeItem item, StepProgress progress)
    {
        var before = WifiState.Parse(item.Before);
        Check(item, before is not null);
        before!.Set();
        WhatRan.StartAgain(item);
    }

    /// <summary>Any program can write a plan or an undo record, and this runs with administrator rights.</summary>
    static void Check(ChangeItem item, bool isKnownState)
    {
        if (!isKnownState || !item.Target.Equals(WifiState.Service, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Stellwerk only turns Wi-Fi off or back to what it was.");
    }
}
