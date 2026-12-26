using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>Turns closing things after each start on or off, for the user who asks for it.</summary>
public sealed class AfterStartOperation : SwitchOperation
{
    public const string Id = "afterstart";
    const string User = "user", What = "Closing after each start";

    public static ChangeItem Plan(bool on) => new()
    {
        Op = Id,
        Target = "after start",
        After = on ? On : Off,
        Label = LabelOf(What, on),
        Data = { [User] = Account.Me },       // the elevated helper runs under another account
    };

    public override string Name => Id;
    public override string LabelOf(ChangeItem item) => LabelOf(What, item.After == On);
    protected override bool IsOn(ChangeItem item) => AfterStart.IsOnFor(item.Data[User]);

    protected override void Turn(ChangeItem item, bool on)
    {
        var userId = Account.MustBeMine(item.Data[User]);
        if (on) AfterStart.TurnOn(Environment.ProcessPath!, userId);
        else AfterStart.TurnOff(userId);
    }
}
