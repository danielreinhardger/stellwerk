using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>
/// Starts printing until the next restart, or stops it. Unlike the other services on the list, Windows does not start this one when a
/// program needs it, and only administrators may.
/// </summary>
/// <param name="isPrinting">Asks Windows, unless a test hands in something else.</param>
public sealed class PrintOperation(Func<bool>? isPrinting = null) : SwitchOperation
{
    public const string Id = "printing", Service = "Spooler";

    readonly Func<bool> _isPrinting = isPrinting ?? PrintQueue.IsBusy;

    /// <summary>
    /// Everything that turning it on or off takes. Off also means that it no longer starts with Windows, and a service that is disabled
    /// has to be set to manual before it can start. Only these two are kept for undo.
    /// </summary>
    /// <param name="startType">When the service starts now.</param>
    public static ChangeSet Plan(bool on, string? startType)
    {
        var setsManual = on ? startType == StartType.Disabled : startType is not null && StartType.IsAutomatic(startType);
        var step = new ChangeItem { Op = Id, Target = Service, After = on ? On : Off, Label = LabelOf("Printing", on) };
        return new()
        {
            Area = "Services",
            Title = on ? "Turn on printing" : "Turn off printing",
            Journaled = setsManual,
            Items = !setsManual ? [step]
                : on ? [ServiceOperation.Plan(Service, StartType.Manual), step]
                : [step, ServiceOperation.Plan(Service, StartType.Manual)],
        };
    }

    public override string Name => Id;
    public override string LabelOf(ChangeItem item) => LabelOf("Printing", item.After == On);

    /// <summary>Also runs without administrator rights, as the user whose network printers matter.</summary>
    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        base.Prepare(items);
        if (WindowsServices.StartTypeOf(Service) is null) throw new InvalidOperationException("This Windows cannot print.");
        if (items.Any(i => i.After == Off) && _isPrinting())
            throw new InvalidOperationException("A document is still waiting for the printer. Turn printing off when it is done.");
    }

    protected override bool IsOn(ChangeItem item) => WindowsServices.IsRunning(Service);

    protected override void Turn(ChangeItem item, bool on)
    {
        if (on) WindowsServices.Start(Service);
        else WindowsServices.Stop(Service);
    }
}
