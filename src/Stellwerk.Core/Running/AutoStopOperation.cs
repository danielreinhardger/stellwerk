using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Running;

/// <summary>Turns automatic stopping of unused services on or off.</summary>
public sealed class AutoStopOperation : SwitchOperation
{
    public const string Id = "autostop";
    const string What = "Automatic stopping";

    public static ChangeItem Plan(bool on) => new()
    {
        Op = Id,
        Target = "idle services",
        After = on ? On : Off,
        Label = LabelOf(What, on),
    };

    public override string Name => Id;
    public override string LabelOf(ChangeItem item) => LabelOf(What, item.After == On);
    protected override bool IsOn(ChangeItem item) => AutoStop.IsOn;

    protected override void Turn(ChangeItem item, bool on)
    {
        if (on) AutoStop.TurnOn(Environment.ProcessPath!);
        else AutoStop.TurnOff();
    }
}
