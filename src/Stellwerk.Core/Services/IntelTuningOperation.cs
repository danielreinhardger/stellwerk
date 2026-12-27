using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>
/// Turns Intel Dynamic Tuning off, or on again. On a laptop it can take part in cooling, so there it stays on. Target = its hardware id.
/// </summary>
/// <param name="find">Asks Windows, unless a test hands in something else.</param>
/// <param name="hasBattery">The same.</param>
public sealed class IntelTuningOperation(Func<IDevice?>? find = null, Func<bool>? hasBattery = null) : SwitchOperation
{
    public const string Id = "inteltuning";

    readonly Func<IDevice?> _find = find ?? IntelTuning.Find;
    readonly Func<bool> _hasBattery = hasBattery ?? (() => Battery.IsThere);

    public static ChangeItem Plan(bool on) =>
        new() { Op = Id, Target = IntelTuning.HardwareId, After = on ? On : Off, Label = LabelOf(IntelTuning.Name, on) };

    /// <summary>Whether Stellwerk turned it off and has a record to undo that.</summary>
    public static bool TurnedOffHere(ChangeHistory history) =>
        history.InForce(Id).GetValueOrDefault(IntelTuning.HardwareId)?.After == Off;

    public override string Name => Id;
    public override string LabelOf(ChangeItem item) => LabelOf(IntelTuning.Name, item.After == On);

    protected override bool IsOn(ChangeItem item) => _find()?.IsOn == true;

    /// <summary>Not asked before an undo, which only brings back what was there.</summary>
    public override void Apply(ChangeItem item, StepProgress progress)
    {
        if (item.After != On && _hasBattery())
            throw new InvalidOperationException($"This PC has a battery, so {IntelTuning.Name} stays on. It may need it for cooling.");
        base.Apply(item, progress);
    }

    /// <summary>Any program can write a plan or an undo record, and this runs with administrator rights.</summary>
    protected override void Turn(ChangeItem item, bool on)
    {
        if (!item.Target.Equals(IntelTuning.HardwareId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Stellwerk turns no other device on or off than {IntelTuning.Name}.");
        var device = _find() ?? throw new InvalidOperationException($"This PC does not have {IntelTuning.Name}.");
        device.Switch(on);
        if (!on && device.IsWorking) item.Message = "It is still running. It stays off after the next restart.";
    }
}
