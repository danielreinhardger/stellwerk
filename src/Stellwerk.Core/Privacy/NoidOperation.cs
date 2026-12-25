using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Privacy;

/// <summary>
/// Drives noid-privacy through its documented unattended interface. Target = modules. After = "apply", "preview" or "verify".
/// Its own sealed backups do the restoring, because it changes hundreds of settings.
/// </summary>
/// <param name="release">What may run. Null = the one that Stellwerk knows.</param>
public sealed partial class NoidOperation(GitHubRelease? release = null) : Operation
{
    public const string Id = "noid";
    const string Zip = "zip", Dns = "dns", Mode = "privacy", Session = "session", Start = "start", Result = "verify";
    const string Applying = "apply", Previewing = "preview", Verifying = "verify";
    const int Success = 0, SuccessAfterRestart = 10;

    /// <summary>Program Files, because scripts that run elevated must not sit where a normal program can edit them.</summary>
    static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Stellwerk", "noid-privacy");

    readonly GitHubRelease _release = release ?? Noid.Release;

    /// <param name="zip">Where the release was saved. Its content is checked again before anything of it runs.</param>
    public static ChangeItem Plan(NoidMode mode, NoidChoices choices, string zip)
    {
        var modules = string.Join(", ", choices.Modules);
        var (after, label) = mode switch
        {
            NoidMode.Apply => (Applying, "noid-privacy: " + modules),
            NoidMode.Preview => (Previewing, "Preview only: " + modules),
            _ => (Verifying, "Check current protection"),
        };
        return new()
        {
            Op = Id,
            Target = string.Join(",", choices.Modules),
            After = after,
            Label = label,
            Data =
            {
                [Zip] = zip,
                [Dns] = choices.Dns,
                [Mode] = choices.PrivacyMode,
            },
        };
    }

    /// <summary>What a check found, as one sentence. Null when this item was no check or did not finish.</summary>
    public static string? VerifiedSummary(ChangeItem item) => item.Data.GetValueOrDefault(Result) is { } json ? Noid.Summary(json) : null;

    public override string Name => Id;
    public override bool NeedsAdmin(ChangeItem item) => true;
    /// <summary>Not readable: the backup of noid-privacy is the record.</summary>
    public override string? Read(ChangeItem item) => null;

    /// <summary>The backup is only known at the end of a run, so the time has to do when the run is interrupted.</summary>
    public override void Prepare(IReadOnlyList<ChangeItem> items)
    {
        foreach (var item in items) item.Data[Start] = DateTime.UtcNow.ToString("O");
    }

    public override void Apply(ChangeItem item, StepProgress progress)
    {
        var script = Install(item);
        if (item.After == Verifying) Verify(item, Path.GetDirectoryName(script)!, progress);
        else Harden(item, script, progress);
    }

    static void Harden(ChangeItem item, string script, StepProgress progress)
    {
        var home = Path.GetDirectoryName(script)!;
        var choices = new NoidChoices(item.Target.Split(','), item.Data[Dns], item.Data[Mode]);
        if (choices.Modules.Any(m => !Noid.Modules.Any(known => known.Id == m)))
            throw new InvalidOperationException("Unknown noid-privacy module.");

        var config = Noid.BuildConfig(File.ReadAllText(Path.Combine(home, "config.json")), choices);
        var environment = new Dictionary<string, string>
        {
            ["NOIDPRIVACY_NONINTERACTIVE"] = "true",
            ["NOIDPRIVACY_CONFIG_JSON_BASE64"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(config)),
        };
        var modules = string.Join(",", choices.Modules.Select(Quote));
        var dryRun = item.After == Previewing ? " -DryRun" : "";

        var before = Noid.SessionsOf(home);
        var result = PowerShell($"& {Quote(script)} -Modules @({modules}){dryRun}; exit $LASTEXITCODE", home, progress, environment);
        var backup = Noid.SessionsOf(home).Except(before).ToList() is [var single] ? single : null;
        if (backup is not null) item.Data[Session] = backup;
        item.Message = Judge(result, item.After == Previewing, hasBackup: backup is not null);
    }

    /// <summary>What to tell about a run, or null when there is nothing to add. Throws when nothing was done.</summary>
    static string? Judge(ToolResult result, bool isPreview, bool hasBackup)
    {
        if (result.ExitCode is Success or SuccessAfterRestart)
            return isPreview ? "Preview finished. Nothing was changed."
                : result.ExitCode == SuccessAfterRestart ? "Restart Windows to finish."
                : null;

        var status = ResultLine().Match(result.Output) is { Success: true } line
            ? (string?)JsonNode.Parse(line.Groups[1].Value)?["status"]
            : null;
        // A partial run still changed things and still has a backup, so it has to stay undoable.
        if (hasBackup)
            return $"noid-privacy finished with status {status ?? "unknown"} (code {result.ExitCode}). What it changed can be undone.";
        var reason = status is null ? "" : $" ({status})";
        throw new InvalidOperationException($"noid-privacy stopped with code {result.ExitCode}{reason}. See the log above.");
    }

    static void Verify(ChangeItem item, string home, StepProgress progress)
    {
        var result = PowerShell($"& {Quote(Path.Combine(home, "Tools", "Verify-Complete-Hardening.ps1"))}", home, progress);
        if (VerifyLine().Match(result.Output) is not { Success: true } line)
            throw new InvalidOperationException("The check ended without a result. See the log above.");
        item.Data[Result] = line.Groups[1].Value.Trim();
        item.Message = VerifiedSummary(item);
    }

    public override void Undo(ChangeItem item, StepProgress progress)
    {
        if (BackupOf(item) is not { } backup) throw new InvalidOperationException("noid-privacy has no backup of this run.");
        var home = Path.GetDirectoryName(Path.GetDirectoryName(backup)!)!;
        var command = $"& {Quote(Path.Combine(home, Noid.ScriptName))} -RestoreSessionPath {Quote(backup)}; exit $LASTEXITCODE";
        var result = PowerShell(command, home, progress);
        if (result.ExitCode is Success or SuccessAfterRestart) return;
        throw new InvalidOperationException($"noid-privacy could not restore everything (code {result.ExitCode}). See the log above.");
    }

    /// <summary>The backup of a run, if it exists and really sits where Stellwerk's own copy keeps them.</summary>
    static string? BackupOf(ChangeItem item)
    {
        if (item.Data.GetValueOrDefault(Session) is not { } folder) return BackupOfInterrupted(item);
        var isOwn = Path.GetFullPath(folder).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        return isOwn && Directory.Exists(folder) ? folder : null;
    }

    static string? BackupOfInterrupted(ChangeItem item)
    {
        var isKnown = DateTime.TryParse(item.Data.GetValueOrDefault(Start), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
            out var start);
        if (!isKnown || !Directory.Exists(Root)) return null;
        var scripts = Directory.GetDirectories(Root).Select(ScriptIn).OfType<string>();
        return Noid.BackupSince(start, scripts.Select(script => Path.GetDirectoryName(script)!));
    }

    /// <summary>Unpacks the release unless it is there already. Returns the path of its script.</summary>
    string Install(ChangeItem item)
    {
        var folder = Path.Combine(Root, _release.Tag);
        if (ScriptIn(folder) is { } installed) return installed;

        var content = File.ReadAllBytes(item.Data[Zip]);       // checked and unpacked from the same bytes
        if (!_release.Matches(content)) throw new InvalidOperationException("The noid-privacy download does not match its checksum.");
        using var archive = new ZipArchive(new MemoryStream(content));
        // Unpacked next to the target and then renamed, so an interrupted run never leaves half a tool behind.
        var part = folder + ".part";
        if (Directory.Exists(part)) Directory.Delete(part, recursive: true);
        archive.ExtractToDirectory(part);
        Directory.Move(part, folder);
        return ScriptIn(folder) ?? throw new FileNotFoundException($"{Noid.ScriptName} is missing in the download.");
    }

    static string? ScriptIn(string folder) => Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder, Noid.ScriptName, SearchOption.AllDirectories).FirstOrDefault()
        : null;

    /// <summary>
    /// PowerShell looks into the user's Documents first, where any program could put a module for these scripts to load. That can only be
    /// changed from the inside, and then also holds for what the scripts start.
    /// </summary>
    static string ProtectedModules => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules") + ";"
        + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsPowerShell\Modules");

    static ToolResult PowerShell(string command, string home, StepProgress progress,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var program = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string[] arguments =
        [
            "-NoProfile", "-ExecutionPolicy", "Bypass",
            "-Command", $"$env:PSModulePath = {Quote(ProtectedModules)}; [Console]::OutputEncoding=[Text.Encoding]::UTF8; {command}",
        ];
        return CommandLineTool.Run(program, arguments, environment: environment, folder: home, onLine: line =>
        {
            if (!line.StartsWith("NOID_")) progress.Log("  " + line.TrimEnd());       // results for programs, not for people
        });
    }

    static string Quote(string text) => "'" + text.Replace("'", "''") + "'";

    [GeneratedRegex("NOID_RESULT_JSON=(.+)")] private static partial Regex ResultLine();
    [GeneratedRegex("NOID_VERIFY_JSON=(.+)")] private static partial Regex VerifyLine();
}
