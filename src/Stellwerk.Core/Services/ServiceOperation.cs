using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>Sets when a service starts. Target = its name. Before/After = start type.</summary>
public sealed class ServiceOperation : Operation
{
    public const string Id = "service";
    const string WasRunning = "running", StoppedWithIt = "dependents";

    public static ChangeItem Plan(string service, string startType) => new()
    {
        Op = Id,
        Target = service,
        After = startType,
        Label = LabelOf(service, WindowsServices.StartTypeOf(service), startType),
    };

    static string LabelOf(string service, string? from, string? to) => $"{service}: {from} → {to}";

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => true;
    public override string? Read(ChangeItem item) => WindowsServices.StartTypeOf(item.Target);
    public override string LabelOf(ChangeItem item) => item.Before is null ? item.Label : LabelOf(item.Target, item.Before, item.After);

    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        base.Prepare(items);
        foreach (var item in items)
        {
            if (item.Before is null) throw new InvalidOperationException($"Service {item.Target} does not exist.");
            item.Data[WasRunning] = WindowsServices.IsRunning(item.Target).ToString();
            if (StartType.IsAutomatic(item.After!)) continue;
            // Windows stops them as well, so undo has to start them again.
            var others = WindowsServices.Dependents(item.Target).FindAll(WindowsServices.IsRunning);
            if (others.Count > 0) item.Data[StoppedWithIt] = string.Join(',', others);
        }
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        CheckTarget(item.Target);
        CheckStartType(item.Target, item.After!, isUndo: false);
        WindowsServices.SetStartType(item.Target, item.After!);
        if (Read(item) != item.After) throw new InvalidOperationException("Windows did not accept the new start type.");
        if (!StartType.IsAutomatic(item.After!) && !WindowsServices.Stop(item.Target))
            item.Message = "Start type is set, but it is still running. It takes effect at the next restart.";
    }

    // Both checks are also made when undoing: any program can write a plan or an undo record, and this runs with administrator rights.

    static void CheckTarget(string service)
    {
        if (ServiceCatalog.IsCritical(service))
            throw new InvalidOperationException("Windows needs this service. Stellwerk does not change it.");
        if (WindowsServices.IsDriver(service)) throw new InvalidOperationException("This is a driver. Stellwerk does not change drivers.");
        if (WindowsServices.StartTypeOf(service) is null) throw new InvalidOperationException($"Service {service} does not exist.");
        if (WindowsServices.IsInstance(service))
            throw new InvalidOperationException("This service belongs to one signed-in user. Stellwerk does not change it.");
        if (WindowsServices.Dependents(service).Find(ServiceCatalog.IsCritical) is { } needsIt)      // Windows would stop it as well
            throw new InvalidOperationException($"Windows needs {needsIt}, which needs this service. Stellwerk does not change it.");
    }

    /// <summary>Services from the list can get any start type. Those of other vendors are only ever set to manual, and back.</summary>
    static void CheckStartType(string service, string startType, bool isUndo)
    {
        if (ServiceCatalog.Default.RuleFor(service) is not null) return;
        if (startType == StartType.Disabled)
            throw new InvalidOperationException("Stellwerk only disables services that are on its list.");
        var isWayBack = isUndo && StartType.IsAutomatic(startType);
        if (!ServiceReport.IsOtherVendors(service, out _) || !isWayBack && startType != StartType.Manual)
            throw new InvalidOperationException("This service is not on Stellwerk's list, so it is not changed.");
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        CheckTarget(item.Target);
        CheckStartType(item.Target, item.Before!, isUndo: true);
        WindowsServices.SetStartType(item.Target, item.Before!);
        if (item.Data.GetValueOrDefault(WasRunning) != bool.TrueString) return;
        WindowsServices.Start(item.Target);
        var stopped = item.Data.GetValueOrDefault(StoppedWithIt)?.Split(',') ?? [];
        foreach (var service in WindowsServices.Dependents(item.Target).Intersect(stopped)) WindowsServices.Start(service);
    }
}
