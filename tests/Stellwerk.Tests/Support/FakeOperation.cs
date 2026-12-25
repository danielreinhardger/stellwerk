using Stellwerk.Core.Changes;

namespace Stellwerk.Tests.Support;

/// <summary>Changes values in memory instead of the PC, and notes the order of what it is asked to do.</summary>
sealed class FakeOperation(string name = FakeOperation.Id) : Operation
{
    public const string Id = "fake";

    /// <summary>What a target has that was never set.</summary>
    public const string Untouched = "old";

    /// <summary>The "PC": one value per target.</summary>
    public Dictionary<string, string> State { get; } = [];
    /// <summary>Targets that cannot be changed.</summary>
    public HashSet<string> Broken { get; } = [];
    /// <summary>Targets that need administrator rights.</summary>
    public HashSet<string> Protected { get; } = [];
    public List<string> Calls { get; } = [];
    public Action OnRead { get; set; } = () => { };
    /// <summary>Happens before each step. May throw.</summary>
    public Action<ChangeItem> OnStep { get; set; } = _ => { };

    public static ChangeItem Plan(string target, string after) => new() { Op = Id, Target = target, Label = target, After = after };

    public override string Name => name;
    public override bool NeedsAdmin(ChangeItem item) => Protected.Contains(item.Target);

    public override string? Read(ChangeItem item)
    {
        OnRead();
        return State.GetValueOrDefault(item.Target, Untouched);
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        OnStep(item);
        if (Broken.Contains(item.Target)) throw new InvalidOperationException("broken");
        Calls.Add("apply " + item.Target);
        State[item.Target] = item.After!;
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        OnStep(item);
        Calls.Add("undo " + item.Target);
        State[item.Target] = item.Before!;
    }
}
