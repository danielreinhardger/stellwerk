using System.Text.Json.Nodes;

namespace Stellwerk.Core.Privacy;

public enum NoidMode
{
    Apply,
    /// <summary>Shows what would change and changes nothing.</summary>
    Preview,
    /// <summary>Checks what is in place right now.</summary>
    Verify,
}

public sealed record NoidModule(string Id, string Title, string What);

public sealed record NoidChoices(IReadOnlyList<string> Modules, string Dns, string PrivacyMode);

/// <summary>A copy of noid-privacy that the user runs by hand.</summary>
/// <param name="Sessions">How many backups it holds.</param>
public sealed record NoidCopy(string Folder, string Version, int Sessions);

/// <summary>What Stellwerk knows about noid-privacy, whose official release does the hardening.</summary>
public static class Noid
{
    public const string ScriptName = "NoIDPrivacy.ps1";
    public const string AntiAI = "AntiAI", KeepDns = "KEEP", RecommendedMode = "MSRecommended";
    const string Repository = "NexusOne23/noid-privacy";
    public const string HomePage = "https://github.com/" + Repository;

    /// <summary>
    /// The only version that runs. It gets administrator rights, so a newer one is looked at first and then entered here, with the SHA-256
    /// that GitHub shows next to the file.
    /// </summary>
    public static GitHubRelease Release { get; } = new(Repository, "v2.3.3", "NoIDPrivacy-v2.3.3.zip",
        "cd18437e8f39d876cedb6438c65383f116e4c58f2d82c542114f9fd502946415");

    public static readonly IReadOnlyList<NoidModule> Modules =
    [
        new("Privacy", "Privacy", "Telemetry, advertising ID, app permissions and suggestions."),
        new(AntiAI, "Windows AI", "Recall, Copilot and AI in Edge, Paint and Notepad. Deletes existing Recall snapshots for good."),
        new("EdgeHardening", "Microsoft Edge", "Security baseline and privacy policies for Edge."),
        new("DNS", "Encrypted DNS", "DNS over HTTPS with the provider you choose. Replaces your router's DNS."),
        new("ASR", "Attack surface reduction", "Defender rules against Office macros, scripts and credential theft."),
        new("SecurityBaseline", "Security baseline",
            "Microsoft's baseline: 425 policies for sign-in, SMB, audit and more. Check NAS access afterwards."),
        new("AdvancedSecurity", "Advanced security", "Turns off Remote Desktop, UPnP and old network protocols, and adds firewall rules."),
    ];
    public static readonly IReadOnlyList<string> DnsProviders = [KeepDns, "Quad9", "Cloudflare", "AdGuard"];
    public static readonly IReadOnlyList<string> PrivacyModes = [RecommendedMode, "Strict", "Paranoid"];

    /// <summary>Copies the user ran by hand. Listed for information, because only the copy itself can restore its backups.</summary>
    public static List<NoidCopy> OtherCopies()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] usual = [Path.Combine(home, "NoIDPrivacy"), @"C:\NoIDPrivacy", Path.Combine(home, @"Downloads\NoIDPrivacy")];
        return [.. usual.Where(folder => File.Exists(Path.Combine(folder, ScriptName)))
            .Select(folder => new NoidCopy(folder, VersionOf(folder), SessionsOf(folder).Count))];
    }

    static string VersionOf(string folder)
    {
        var file = Path.Combine(folder, "VERSION");
        return File.Exists(file) ? File.ReadAllText(file).Trim() : "?";
    }

    /// <summary>The folder of every backup that this copy has made.</summary>
    public static List<string> SessionsOf(string folder)
    {
        var backups = Path.Combine(folder, "Backups");
        return Directory.Exists(backups) ? [.. Directory.GetDirectories(backups, "Session_*")] : [];
    }

    /// <summary>The first backup that was made after a run began. Later ones belong to later runs.</summary>
    public static string? BackupSince(DateTime start, IEnumerable<string> folders) =>
        folders.SelectMany(SessionsOf).Where(s => Directory.GetCreationTimeUtc(s) >= start).MinBy(Directory.GetCreationTimeUtc);

    /// <summary>The shipped configuration with only the chosen modules switched on.</summary>
    public static string BuildConfig(string shipped, NoidChoices choices)
    {
        if (!DnsProviders.Contains(choices.Dns) || !PrivacyModes.Contains(choices.PrivacyMode))
            throw new ArgumentException("Unknown noid-privacy option.");
        var config = JsonNode.Parse(shipped)!;
        var modules = config["modules"]!;
        config["options"]!["nonInteractive"] = true;
        modules["DNS"]!["provider"] = choices.Dns;
        modules["Privacy"]!["mode"] = choices.PrivacyMode;
        foreach (var (name, module) in modules.AsObject()) module!["enabled"] = choices.Modules.Contains(name);
        return config.ToJsonString();
    }

    /// <summary>The result of a check as one sentence.</summary>
    public static string Summary(string verifyJson)
    {
        var result = JsonNode.Parse(verifyJson)!;
        return $"{Count("verified")} in place, {Count("failed")} not in place, "
            + $"{Count("notChecked")} not checked, {Count("notApplicable")} not applicable.";

        int Count(string name) => (int?)result[name] ?? 0;
    }
}
