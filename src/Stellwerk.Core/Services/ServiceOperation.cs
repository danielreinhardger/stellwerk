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
        Label = $"{service}: {WindowsServices.StartTypeOf(service)} → {startType}",
    };

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => true;
    public override string? Read(ChangeItem item) => WindowsServices.StartTypeOf(item.Target);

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
        SetStartType(item.Target, item.After!);
        if (Read(item) != item.After) throw new InvalidOperationException("Windows did not accept the new start type.");
        if (!StartType.IsAutomatic(item.After!) && !WindowsServices.Stop(item.Target))
            item.Message = "Start type is set, but it is still running. It takes effect at the next restart.";
    }

    /// <summary>Also asked when undoing: any program can write an undo record, and this runs with administrator rights.</summary>
    static void SetStartType(string service, string startType)
    {
        if (ServiceCatalog.IsCritical(service))
            throw new InvalidOperationException("Windows needs this service. Stellwerk does not change it.");
        if (WindowsServices.IsDriver(service)) throw new InvalidOperationException("This is a driver. Stellwerk does not change drivers.");
        if (startType == StartType.Disabled && ServiceCatalog.Default.RuleFor(service) is null)
            throw new InvalidOperationException("Stellwerk only disables services that are on its list.");
        WindowsServices.SetStartType(service, startType);
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        SetStartType(item.Target, item.Before!);
        if (item.Data.GetValueOrDefault(WasRunning) != bool.TrueString) return;
        WindowsServices.Start(item.Target);
        var stopped = item.Data.GetValueOrDefault(StoppedWithIt)?.Split(',') ?? [];
        foreach (var service in WindowsServices.Dependents(item.Target).Intersect(stopped)) WindowsServices.Start(service);
    }
}
