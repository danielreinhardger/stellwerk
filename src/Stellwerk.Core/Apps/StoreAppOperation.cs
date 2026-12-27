using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Apps;

/// <summary>Removes Store apps. Target = package family name. Before/After = version, "" for "not installed".</summary>
public sealed class StoreAppOperation : Operation
{
    public const string Id = "appx";
    const string StoreId = "storeId";
    static readonly TimeSpan PatienceWithTheStore = TimeSpan.FromMinutes(1);

    public static ChangeItem PlanRemoval(StoreApp app) => new()
    {
        Op = Id,
        Target = app.Family,
        After = "",
        Label = "Uninstall " + app.Label,
        Data = app.Rule?.StoreId is { } id ? new() { [StoreId] = id } : [],
    };

    public override string Name => Id;
    /// <summary>Apps belong to a user, so this must run as the user and not as the elevated account.</summary>
    public override bool NeedsAdmin(ChangeItem item) => false;
    public override string? Read(ChangeItem item) => StoreApps.Version(item.Target);

    protected override string InShort(ChangeItem item, Direction direction) =>
        StateAfter(item, direction) == "" ? "uninstalled" : "installed";

    static bool IsInstalled(ChangeItem item) => StoreApps.Version(item.Target) != "";

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        progress.Now("Removing");
        StoreApps.Remove(item.Target);
        if (IsInstalled(item)) throw new InvalidOperationException("Windows still lists this app for your account.");
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        if (IsInstalled(item)) return;      // came back by itself, perhaps in a newer version
        try { InstalledPackage.Register(item.Target); }
        catch (Exception e) { InstallFromStore(item, progress, e); }
        if (!IsInstalled(item)) throw new InvalidOperationException("The app did not come back. Reinstall it from the Microsoft Store.");
    }

    static void InstallFromStore(ChangeItem item, StepProgress progress, Exception whyNoLocalCopy)
    {
        if (item.Data.GetValueOrDefault(StoreId) is not { Length: > 0 } id)
        {
            const string advice = "Windows no longer has a local copy. Reinstall it from the Microsoft Store.";
            throw new InvalidOperationException(advice, whyNoLocalCopy);
        }
        progress.Log("  No local copy left, installing from the Microsoft Store…");
        var result = Winget.InstallFromStore(id, progress.Log);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"Reinstall it from the Microsoft Store, winget could not. {Winget.Explain(result)}");
        // The Store reports success before the app is registered for the user.
        Wait.Until(() => IsInstalled(item), PatienceWithTheStore);
    }
}
