using System.Text.RegularExpressions;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Apps;

/// <summary>Updates and removes programs. Target = winget id. Before/After = version, or "" for "not installed".</summary>
public sealed partial class WingetOperation : Operation
{
    public const string Id = "winget";
    /// <summary>One list of everything takes 2 seconds, one question per program takes 1 second each.</summary>
    const int WorthOneList = 3;
    static readonly TimeSpan PatienceWithUninstallers = TimeSpan.FromMinutes(1);
    static readonly string[] Quietly = ["--exact", "--source", Winget.Source, "--silent"];

    public static ChangeItem PlanUpdate(WingetRow program) => new()
    {
        Op = Id,
        Target = program.Id,
        After = program.Available,
        Label = $"{program.Name}: {program.Version} → {program.Available}",
    };

    public static ChangeItem PlanRemoval(string id, string name) => new() { Op = Id, Target = id, After = "", Label = "Uninstall " + name };

    public override string Name => Id;
    /// <summary>Each installer asks for the rights it needs.</summary>
    public override bool NeedsAdmin(ChangeItem item) => false;
    public override string? Read(ChangeItem item) => Winget.InstalledVersion(item.Target);

    protected override string InShort(ChangeItem item, Direction direction) =>
        StateAfter(item, direction) is { Length: > 0 } version ? version : "uninstalled";

    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        if (items.Any(i => i.After == "" && IsOneDrive(i))) OneDrive.MustBeEmpty();
        var installed = (items.Count >= WorthOneList ? Winget.Installed() : []).ToLookup(r => r.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var isClear = installed[item.Target].ToList() is [var single] && !single.Version.EndsWith('…');
            item.Before = isClear ? installed[item.Target].First().Version : Read(item);
        }
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        if (item.After == "") Remove(item, progress);
        else if (item.Before == "") Install(item, progress, item.After!);       // removed after the list of updates was read
        else Change(item, progress, from: item.Before!, Upgrade(item.Target));
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        var now = Winget.InstalledVersion(item.Target);
        if (item.After != "" && !WingetRow.IsExact(item.Before!))
            throw new InvalidOperationException("The previous version is unknown, so it cannot be restored automatically.");
        if (item.Before == "") Remove(item, progress);
        else if (now == "") Install(item, progress, item.Before!);
        else Change(item, progress, from: now, Replace(item.Target, item.Before!));
    }

    static string[] Install(string id) => ["install", "--id", id, .. Quietly, "--accept-package-agreements"];
    static string[] Upgrade(string id) => ["upgrade", "--id", id, .. Quietly, "--accept-package-agreements", "--include-unknown"];
    static string[] Replace(string id, string version) => [.. Install(id), "--version", version, "--force"];

    static bool IsOneDrive(ChangeItem item) => item.Target.Equals(OneDrive.WingetId, StringComparison.OrdinalIgnoreCase);

    static void Remove(ChangeItem item, StepProgress progress)
    {
        var synced = IsOneDrive(item) ? OneDrive.SyncedFolders() : null;
        progress.Now("Removing");
        if (!Finish(item, Winget.Run(["uninstall", "--id", item.Target, .. Quietly], progress.Log))) return;
        // Many uninstallers hand over to a copy of themselves, so winget reports success while they are still at work.
        if (!Wait.Until(() => Winget.InstalledVersion(item.Target) == "", PatienceWithUninstallers))
            throw new InvalidOperationException("It is still installed. Its uninstaller may have been cancelled.");
        if (synced is not null) OneDrive.RemoveTraces(synced);
    }

    /// <summary>Installs a version, or the current one when that is no longer offered or was never known.</summary>
    static void Install(ChangeItem item, StepProgress progress, string version)
    {
        var exact = WingetRow.IsExact(version);
        var result = Follow(progress, exact ? [.. Install(item.Target), "--version", version] : Install(item.Target));
        if (result.ExitCode != 0 && exact)
        {
            progress.Log($"  Version {version} is no longer offered, installing the current one…");
            result = Follow(progress, Install(item.Target));
        }
        if (Finish(item, result)) CheckInstalled(item);
    }

    static void Change(ChangeItem item, StepProgress progress, string from, string[] arguments)
    {
        if (!Finish(item, Follow(progress, arguments))) return;
        var now = CheckInstalled(item);
        if (now == from && from != "Unknown") throw new InvalidOperationException($"winget finished, but the version is still {now}.");
    }

    static string CheckInstalled(ChangeItem item) => Winget.InstalledVersion(item.Target) is { Length: > 0 } version
        ? version
        : throw new InvalidOperationException("winget finished, but the app is not installed.");

    /// <summary>False when a restart has to finish it, so there is nothing to check yet.</summary>
    static bool Finish(ChangeItem item, ToolResult result)
    {
        if (result.ExitCode == Winget.RestartToFinish)
        {
            item.Message = "Restart the PC to finish this.";
            return false;
        }
        return result.ExitCode == 0 ? true : throw new InvalidOperationException(Winget.Explain(result));
    }

    /// <summary>Runs winget and tells from its output how far it is.</summary>
    static ToolResult Follow(StepProgress progress, string[] arguments)
    {
        var loading = false;
        progress.Now("Preparing");
        return Winget.Run(arguments, line =>
        {
            progress.Log(line);
            if (EndsWithAddress().IsMatch(line)) progress.Now("Downloading");
            else if (loading) progress.Now("Installing");       // the first line after a download says that its checksum matches
            loading = EndsWithAddress().IsMatch(line);
        });
    }

    [GeneratedRegex(@"\shttps?://\S+$")] private static partial Regex EndsWithAddress();
}
