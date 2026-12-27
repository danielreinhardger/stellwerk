using Stellwerk.Core.Changes;

namespace Stellwerk.Core.Running;

/// <summary>
/// The same stop through the elevated helper, for when the task is missing. There is nothing to undo: Windows starts these services
/// on request.
/// </summary>
public sealed class StopServiceOperation : Operation
{
    public const string Id = "stopservice";

    public static ChangeItem Plan(string service, string label) => new() { Op = Id, Target = service, Label = label };

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => true;
    public override string? Read(ChangeItem item) => null;

    protected override string InShort(ChangeItem item, Direction direction) => "stopped";

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        if (new OnDemandServices().Stop(item.Target) is { } user) throw new InvalidOperationException($"In use by {user}.");
    }

    public override void Undo(ChangeItem item, StepProgress progress) { }
}
