using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Running;

/// <summary>Turns something on or off that then runs by itself, as a scheduled task. Before/After = "on" or "off".</summary>
public abstract class SwitchOperation : Operation
{
    protected const string On = "on", Off = "off";

    protected abstract bool IsOn(ChangeItem item);
    protected abstract void Turn(ChangeItem item, bool on);

    public override bool NeedsAdmin(ChangeItem item) => true;
    public override string? Read(ChangeItem item) => IsOn(item) ? On : Off;
    public override void Apply(ChangeItem item, StepProgress progress) => Set(item, item.After == On);
    public override void Undo(ChangeItem item, StepProgress progress) => Set(item, item.Before == On);

    void Set(ChangeItem item, bool on)
    {
        Turn(item, on);
        if (IsOn(item) != on) throw new InvalidOperationException("Windows did not accept the scheduled task.");
    }
}
