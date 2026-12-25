using System.Security.Principal;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>Turns closing things after each start on or off, for the user who asks for it.</summary>
public sealed class AfterStartOperation : SwitchOperation
{
    public const string Id = "afterstart";
    const string User = "user";

    public static ChangeItem Plan(bool on) => new()
    {
        Op = Id,
        Target = "after start",
        After = on ? On : Off,
        Label = on ? "Closing after each start: off → on" : "Closing after each start: on → off",
        Data = { [User] = RegistryValues.Me },       // the elevated helper runs under another account
    };

    public override string Name => Id;
    protected override bool IsOn(ChangeItem item) => AfterStart.IsOnFor(item.Data[User]);

    protected override void Turn(ChangeItem item, bool on)
    {
        var userId = new SecurityIdentifier(item.Data[User]).Value;     // refuses anything that is no user id
        if (on) AfterStart.TurnOn(Environment.ProcessPath!, userId);
        else AfterStart.TurnOff(userId);
    }
}
