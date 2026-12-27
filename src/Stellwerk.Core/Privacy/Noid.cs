using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Stellwerk.Core.Pc;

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
public static partial class Noid
{
    public const string ScriptName = "NoIDPrivacy.ps1";
    public const string Privacy = "Privacy", AntiAI = "AntiAI", EncryptedDns = "DNS";
    public const string KeepDns = "KEEP", RecommendedMode = "MSRecommended";
    const string Repository = "NexusOne23/noid-privacy", Backups = "Backups";
    const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    public const string HomePage = "https://github.com/" + Repository;

    /// <summary>
    /// Stellwerk's own copy with its backups and notes. In Program Files, because scripts that run elevated must not sit where a normal
    /// program can edit them.
    /// </summary>
    internal static string Root =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Stellwerk", "noid-privacy");

    /// <summary>
    /// The only version that runs. It gets administrator rights, so a newer one is looked at first and then entered here, with the SHA-256
    /// that GitHub shows next to the file.
    /// </summary>
    public static GitHubRelease Release { get; } = new(Repository, "v2.3.3", "NoIDPrivacy-v2.3.3.zip",
        "cd18437e8f39d876cedb6438c65383f116e4c58f2d82c542114f9fd502946415");

    public static readonly IReadOnlyList<NoidModule> Modules =
    [
        new(Privacy, "Privacy", "Telemetry, advertising ID, app permissions and suggestions."),
        new(AntiAI, "Windows AI", "Recall, Copilot and AI in Edge, Paint and Notepad. Deletes existing Recall snapshots for good."),
        new("EdgeHardening", "Microsoft Edge", "Security baseline and privacy policies for Edge."),
        new(EncryptedDns, "Encrypted DNS", "DNS over HTTPS with the provider you choose. Replaces your router's DNS."),
        new("ASR", "Attack surface reduction", "Defender rules against Office macros, scripts and credential theft."),
        new("SecurityBaseline", "Security baseline",
            "Microsoft's baseline: 425 policies for sign-in, SMB, audit and more. Check NAS access afterwards."),
        new("AdvancedSecurity", "Advanced security", "Turns off Remote Desktop, UPnP and old network protocols, and adds firewall rules."),
    ];
    public static readonly IReadOnlyList<string> DnsProviders = [KeepDns, "Quad9", "Cloudflare", "AdGuard"];
    public static readonly IReadOnlyList<string> PrivacyModes = [RecommendedMode, "Strict", "Paranoid"];

    /// <summary>What it is called on the page. An id that Stellwerk does not know stands for itself.</summary>
    internal static string TitleOf(string id) => Modules.FirstOrDefault(known => known.Id == id)?.Title ?? id;

    /// <summary>What was in place after the last check, change or undo. Null when nobody has checked, or it is not known now.</summary>
    public static NoidCheck? LastCheck() => new NoidCheckNote(Root).Read();

    /// <summary>Copies the user ran by hand. Listed for information, because only the copy itself can restore its backups.</summary>
    public static List<NoidCopy> OtherCopies()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] usual = [Path.Combine(home, "NoIDPrivacy"), @"C:\NoIDPrivacy", Path.Combine(home, @"Downloads\NoIDPrivacy")];
        return [.. usual.Select(CopyIn).OfType<NoidCopy>()];
    }

    /// <summary>
    /// Null when there is none, or when it is not the user's: everybody may make a folder at the top of the drive, and Stellwerk must not
    /// recommend to keep what someone else has put there.
    /// </summary>
    internal static NoidCopy? CopyIn(string folder)
    {
        try
        {
            var home = new DirectoryInfo(folder);
            if (!home.Exists || LocalPath.IsLink(folder) || !IsTrusted(home) || !File.Exists(Path.Combine(folder, ScriptName))) return null;
            var sessions = LocalPath.IsLink(Path.Combine(folder, Backups)) ? 0 : SessionsOf(folder).Count;
            return new(folder, VersionOf(folder), sessions);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>True when it belongs to this user or to administrators, and nobody else can change what is in it.</summary>
    static bool IsTrusted(DirectoryInfo folder)
    {
        const FileSystemRights change = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
            | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        var rights = folder.GetAccessControl();
        return IsFriend((SecurityIdentifier?)rights.GetOwner(typeof(SecurityIdentifier)))
            && rights.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Where(rule => rule.AccessControlType == AccessControlType.Allow && (rule.FileSystemRights & change) != 0)
                .All(rule => IsFriend((SecurityIdentifier)rule.IdentityReference));
    }

    static bool IsFriend(SecurityIdentifier? who) => who is not null && (who.Value is TrustedInstaller || who.Value == Account.Me
        || who.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || who.IsWellKnown(WellKnownSidType.LocalSystemSid)
        || who.IsWellKnown(WellKnownSidType.CreatorOwnerSid));

    /// <summary>"?" for anything that does not look like a version.</summary>
    static string VersionOf(string folder)
    {
        const int longest = 40;
        var file = new FileInfo(Path.Combine(folder, "VERSION"));
        if (!file.Exists || LocalPath.IsLink(file.FullName) || file.Length > longest) return "?";
        var text = File.ReadAllText(file.FullName).Trim();
        return Version().IsMatch(text) ? text : "?";
    }

    [GeneratedRegex(@"^v?\d+(\.\d+){1,3}\z")] private static partial Regex Version();

    /// <summary>
    /// The folder of every backup that this copy has made. When a part fails before it changes anything, noid-privacy keeps what it had
    /// saved by then in a folder of its own, which it refuses to restore.
    /// </summary>
    public static List<string> SessionsOf(string folder)
    {
        var backups = Path.Combine(folder, Backups);
        return Directory.Exists(backups)
            ? [.. Directory.GetDirectories(backups, "Session_*").Where(b => !Path.GetFileName(b).Contains("_Incomplete_"))]
            : [];
    }

    /// <summary>The shipped configuration with only the chosen modules switched on.</summary>
    public static string BuildConfig(string shipped, NoidChoices choices)
    {
        if (!DnsProviders.Contains(choices.Dns) || !PrivacyModes.Contains(choices.PrivacyMode))
            throw new ArgumentException("Unknown noid-privacy option.");
        var config = JsonNode.Parse(shipped)!;
        var modules = config["modules"]!;
        config["options"]!["nonInteractive"] = true;
        modules[EncryptedDns]!["provider"] = choices.Dns;
        modules[Privacy]!["mode"] = choices.PrivacyMode;
        foreach (var (name, module) in modules.AsObject()) module!["enabled"] = choices.Modules.Contains(name);
        return config.ToJsonString();
    }
}
