using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;

namespace Stellwerk.Core.Topics;

/// <summary>Turns off a scheduled task that came with Windows. Target = its path. Before/After = "on" or "off".</summary>
public sealed class TaskOperation : SwitchOperation
{
    public const string Id = "task";

    public static ChangeItem PlanOff(string path) => new() { Op = Id, Target = path, After = Off, Label = LabelOf(path, on: false) };

    public static string NameOf(string path) => path[(path.LastIndexOf('\\') + 1)..];

    static new string LabelOf(string path, bool on) => SwitchOperation.LabelOf($"Task {NameOf(path)}", on);

    public override string Name => Id;
    public override string LabelOf(ChangeItem item) => LabelOf(item.Target, item.After == On);

    protected override bool IsOn(ChangeItem item) => new WindowsTask(item.Target).IsEnabled == true;

    /// <summary>Any program can write a plan or an undo record, and this runs with administrator rights.</summary>
    protected override void Turn(ChangeItem item, bool on)
    {
        if (!TopicCatalog.HasTask(item.Target))
            throw new InvalidOperationException("This task is not on Stellwerk's list, so it is not changed.");
        new WindowsTask(item.Target).Switch(on);
    }
}
