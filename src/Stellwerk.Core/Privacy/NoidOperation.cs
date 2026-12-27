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
    /// <summary>A script that cannot be opened leaves no code, and PowerShell would report that as success.</summary>
    internal const string ExitWithItsCode = "if ($null -eq $LASTEXITCODE) { 'The script did not run.'; exit 97 }; exit $LASTEXITCODE";

    /// <summary>Program Files, because scripts that run elevated must not sit where a normal program can edit them.</summary>
    static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Stellwerk", "noid-privacy");

    readonly GitHubRelease _release = release ?? Noid.Release;

    /// <param name="zip">Where the release was saved. Its content is checked again before anything of it runs.</param>
    public static ChangeItem Plan(NoidMode mode, NoidChoices choices, string zip)
    {
        var after = mode switch
        {
            NoidMode.Apply => Applying,
            NoidMode.Preview => Previewing,
            _ => Verifying,
        };
        return new()
        {
            Op = Id,
            Target = string.Join(",", choices.Modules),
            After = after,
            Label = LabelOf(after, choices.Modules),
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
    public override string LabelOf(ChangeItem item) => LabelOf(item.After, item.Target.Split(','));

    static string LabelOf(string? after, IEnumerable<string> modules) => after switch
    {
        Applying => "noid-privacy: " + string.Join(", ", modules),
        Previewing => "Preview only: " + string.Join(", ", modules),
        _ => "Check current protection",
    };

    /// <summary>The time names the run, also when it is interrupted before its backup is known (<see cref="NoidRuns"/>).</summary>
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
        var run = item.After == Applying ? Runs.Begin(item.Data[Start], Account.SignedIn, item.Target, before) : null;
        var result = PowerShell($"& {Quote(script)} -Modules @({modules}){dryRun}; {ExitWithItsCode}", home, progress, environment);
        var backup = Noid.SessionsOf(home).Except(before).ToList() is [var single] ? single : null;
        if (backup is not null) item.Data[Session] = backup;
        if (run is not null) Runs.Finish(item.Data[Start], run, backup);
        item.Message = Judge(result, item.After == Previewing, hasBackup: backup is not null);
    }

    /// <summary>What to tell about a run, or null when there is nothing to add. Throws when nothing was done.</summary>
    internal static string? Judge(ToolResult result, bool isPreview, bool hasBackup)
    {
        if (result.ExitCode is Success or SuccessAfterRestart)
            return isPreview ? "Preview finished. Nothing was changed."
                : result.ExitCode == SuccessAfterRestart ? "Restart Windows to finish."
                : null;

        var report = ResultLine().Match(result.Output) is { Success: true } line ? JsonNode.Parse(line.Groups[1].Value) : null;
        var status = (string?)report?["status"];
        // A partial run still changed things and still has a backup, so it has to stay undoable.
        if (hasBackup)
        {
            var missing = string.Join(", ", NotApplied(report));
            return (missing == "" ? $"noid-privacy finished with status {status ?? "unknown"} (code {result.ExitCode})."
                : $"Not applied: {missing}. The log says why.") + " What was changed can be undone.";
        }
        var reason = status is null ? "" : $" ({status})";
        throw new InvalidOperationException($"noid-privacy stopped with code {result.ExitCode}{reason}. See the log above.");
    }

    /// <summary>The titles of the parts that did not work.</summary>
    static IEnumerable<string> NotApplied(JsonNode? report) =>
        from module in report?["modules"] as JsonArray ?? []
        where (bool?)module?["success"] == false
        let id = (string?)module["name"]
        select Noid.Modules.FirstOrDefault(known => known.Id == id)?.Title ?? id;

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
        if (item.After != Applying || BackupOf(item) is not { } backup)
            throw new InvalidOperationException("noid-privacy has no backup of this run.");
        var home = Path.GetDirectoryName(Path.GetDirectoryName(backup)!)!;
        var command = $"& {Quote(Path.Combine(home, Noid.ScriptName))} -RestoreSessionPath {Quote(backup)}; {ExitWithItsCode}";
        var result = PowerShell(command, home, progress);
        if (result.ExitCode is Success or SuccessAfterRestart) return;
        throw new InvalidOperationException($"noid-privacy could not restore everything (code {result.ExitCode}). See the log above.");
    }

    static NoidRuns Runs => new(Path.Combine(Root, "runs"));

    /// <summary>The backup of a run, if it exists, belongs to it and really sits where Stellwerk's own copy keeps them.</summary>
    static string? BackupOf(ChangeItem item)
    {
        if (!Directory.Exists(Root)) return null;
        var noted = item.Data.GetValueOrDefault(Session) is { } session ? Path.GetFullPath(session) : null;
        List<string> all;
        try
        {
            all = [.. Directory.GetDirectories(Root).Select(ScriptIn).OfType<string>()
                .SelectMany(script => Noid.SessionsOf(Path.GetDirectoryName(script)!))];
        }
        catch (UnauthorizedAccessException) { return null; }        // only administrators can look there, and only they can restore
        var backup = Runs.BackupOf(item.Data.GetValueOrDefault(Start), Account.SignedIn, item.Target, noted, all);
        return backup is not null && IsBackup(backup, Root) ? backup : null;
    }

    /// <summary>The path becomes part of a command, so it may only have the characters that noid-privacy uses for its folders.</summary>
    internal static bool IsBackup(string folder, string root) =>
        folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
        && BackupFolder().IsMatch(folder[(root.Length + 1)..]);

    /// <summary>Unpacks the release unless it is there already. Returns the path of its script.</summary>
    string Install(ChangeItem item)
    {
        var folder = Path.Combine(Root, _release.Tag);
        if (ScriptIn(folder) is { } installed)
        {
            ProtectedFolder.Create(Root);       // version 0.1 left it open to everyone
            return installed;
        }

        var content = File.ReadAllBytes(LocalPath.Require(item.Data[Zip]));       // checked and unpacked from the same bytes
        if (!_release.Matches(content)) throw new InvalidOperationException("The noid-privacy download does not match its checksum.");
        ProtectedFolder.Create(Root);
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
    /// PowerShell looks into the user's Documents first, where any program could put a module for these scripts to load. It adds that
    /// folder by itself, so this can only be changed from the inside, and then also holds for what the scripts start.
    /// </summary>
    static string ProtectedModules => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules") + ";"
        + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsPowerShell\Modules");

    static ToolResult PowerShell(string command, string home, StepProgress progress,
        IReadOnlyDictionary<string, string>? extra = null)
    {
        var environment = CleanEnvironment.Variables();
        // Its scripts would only find out halfway.
        if (environment.FirstOrDefault(variable => variable.Value == "").Key is { } unknown)
            throw new InvalidOperationException($"Windows does not say what {unknown} is, so noid-privacy was not started.");
        foreach (var (name, value) in extra ?? new Dictionary<string, string>()) environment[name] = value;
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

    /// <summary>For PowerShell, a text also ends at the curly and low forms of the single quote.</summary>
    internal static string Quote(string text) => "'" + QuoteMark().Replace(text, "$0$0") + "'";

    [GeneratedRegex("['\u2018-\u201B]")] private static partial Regex QuoteMark();
    [GeneratedRegex(@"^([A-Za-z0-9._-]+\\)+Backups\\Session_[A-Za-z0-9._-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex BackupFolder();
    [GeneratedRegex("NOID_RESULT_JSON=(.+)")] private static partial Regex ResultLine();
    [GeneratedRegex("NOID_VERIFY_JSON=(.+)")] private static partial Regex VerifyLine();
}
