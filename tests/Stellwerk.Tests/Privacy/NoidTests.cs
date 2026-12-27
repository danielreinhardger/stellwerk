using System.Security.AccessControl;
using System.Security.Principal;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

public class NoidTests : TemporaryFolder
{
    static readonly NoidChoices Choices = new(["Privacy", "DNS"], "Quad9", "Strict");

    [Fact]
    public void Config_enables_only_what_was_chosen()
    {
        const string shipped = """
            {
              "modules": {
                "DNS": { "enabled": true, "provider": "Quad9" },
                "Privacy": { "enabled": true, "mode": "Strict" },
                "ASR": { "enabled": true }
              },
              "options": { "nonInteractive": false }
            }
            """;
        const string expected = """{"modules":{"DNS":{"enabled":false,"provider":"KEEP"},"""
            + """ "Privacy":{"enabled":true,"mode":"MSRecommended"},"ASR":{"enabled":false}},"options":{"nonInteractive":true}}""";
        Assert.Equal(expected.Replace(" ", ""), Noid.BuildConfig(shipped, new(["Privacy"], Noid.KeepDns, Noid.RecommendedMode)));
    }

    [Theory]
    [InlineData("Evil", "Strict")]
    [InlineData("Quad9", "Evil")]
    public void Unknown_choices_are_refused(string dns, string mode) =>
        Assert.Throws<ArgumentException>(() => Noid.BuildConfig("{}", new([], dns, mode)));

    [Theory]
    [InlineData(NoidMode.Apply, "apply", "noid-privacy: Privacy, DNS")]
    [InlineData(NoidMode.Preview, "preview", "Preview only: Privacy, DNS")]
    [InlineData(NoidMode.Verify, "verify", "Check current protection")]
    public void Plan_says_what_will_happen(NoidMode mode, string after, string label)
    {
        var item = NoidOperation.Plan(mode, Choices, "x.zip");
        Assert.Equal((after, label, "Privacy,DNS"), (item.After, item.Label, item.Target));
        Assert.True(new NoidOperation().NeedsAdmin(item));
        Assert.Null(new NoidOperation().Read(item));        // its own backup is the record
    }

    [Fact]
    public void Result_of_a_check_is_told_as_a_sentence()
    {
        var item = NoidOperation.Plan(NoidMode.Verify, Choices, "x.zip");
        Assert.Null(NoidOperation.VerifiedSummary(item));
        item.Data["verify"] = """{"verified":610,"failed":12,"notChecked":3}""";
        Assert.Equal("610 in place, 12 not in place, 3 not checked, 0 not applicable.", NoidOperation.VerifiedSummary(item));
    }

    [Fact]
    public void Backups_are_found_by_their_name()
    {
        Assert.Empty(Noid.SessionsOf(Folder));
        Write(@"Backups\Session_1\x.json", "");
        Write(@"Backups\Other\x.json", "");
        Write(@"Backups\Session_2_Incomplete_Privacy\x.json", "");
        Assert.Equal([In("Backups", "Session_1")], Noid.SessionsOf(Folder));
    }

    /// <summary>What a run left behind in which two parts failed before they changed anything.</summary>
    [Fact]
    public void A_run_that_worked_in_part_says_what_is_missing()
    {
        const string report = """NOID_RESULT_JSON={"status":"Failed","modules":[{"name":"Privacy","success":false},"""
            + """{"name":"ASR","success":true},{"name":"AdvancedSecurity","success":false}]}""";
        Assert.Equal("Not applied: Privacy, Advanced security. The log says why. What was changed can be undone.",
            NoidOperation.Judge(new(4, report), isPreview: false, hasBackup: true));
        Assert.Equal("noid-privacy finished with status unknown (code 4). What was changed can be undone.",
            NoidOperation.Judge(new(4, ""), isPreview: false, hasBackup: true));
        var nothing = Assert.Throws<InvalidOperationException>(() => NoidOperation.Judge(new(4, report), false, hasBackup: false));
        Assert.Equal("noid-privacy stopped with code 4 (Failed). See the log above.", nothing.Message);
        Assert.Equal("Restart Windows to finish.", NoidOperation.Judge(new(10, ""), isPreview: false, hasBackup: true));
        Assert.Null(NoidOperation.Judge(new(0, ""), isPreview: false, hasBackup: true));
    }

    [Fact]
    public void The_time_that_names_a_run_is_noted_before_it_starts()
    {
        var item = NoidOperation.Plan(NoidMode.Apply, Choices, "x.zip");
        new NoidOperation().Prepare([item]);
        Assert.InRange(DateTime.Parse(item.Data["start"]).ToUniversalTime(), DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
    }

    [Theory]
    [InlineData("preview", "Preview only: Privacy, DNS")]
    [InlineData("anything else", "Check current protection")]
    public void Only_a_run_that_changed_something_can_be_undone(string after, string label)
    {
        var forged = NoidOperation.Plan(NoidMode.Apply, Choices, "x.zip");
        (forged.After, forged.Label) = (after, "Harmless");
        Assert.Equal(label, new NoidOperation().LabelOf(forged));
        var refused = Assert.Throws<InvalidOperationException>(() => new NoidOperation().Undo(forged, NoObserver.Progress(forged)));
        Assert.Equal("noid-privacy has no backup of this run.", refused.Message);
    }

    /// <summary>The plan comes from a program without rights, so the helper must not run a script from just anywhere.</summary>
    [Fact]
    public void Undo_refuses_a_backup_outside_its_own_folder()
    {
        Write(@"Backups\Session_1\x.json", "");
        AssertFails(Direction.Undo, "noid-privacy has no backup of this run.", ("session", In("Backups", "Session_1")));
        AssertFails(Direction.Undo, "noid-privacy has no backup of this run.");
    }

    /// <summary>The path becomes part of a PowerShell command, and .NET and PowerShell do not read every path the same way.</summary>
    [Theory]
    [InlineData(@"R:\noid\v2.3.3\NoIDPrivacy-v2.3.3\Backups\Session_20261225_081500", true)]
    [InlineData(@"R:\noid\v2.3.3\Backups\Session_1", true)]
    [InlineData(@"R:\noid\Backups\Session_1", false)]
    [InlineData(@"R:\noid-evil\v2.3.3\Backups\Session_1", false)]
    [InlineData(@"R:\noid\v2.3.3\Backups\Session_1\x", false)]
    [InlineData(@"R:\noid\x’;calc;#\Backups\Session_1", false)]
    [InlineData(@"R:\noid\v2.3.3\Backups\Session_1'", false)]
    [InlineData("R:\\noid\\v2.3.3\\Backups\\Session_1\n", false)]
    public void Only_folders_that_noid_privacy_makes_are_backups(string folder, bool isBackup) =>
        Assert.Equal(isBackup, NoidOperation.IsBackup(folder, @"R:\noid"));

    /// <summary>PowerShell ends a text at each of these, not only at the straight quote.</summary>
    [Fact]
    public void No_kind_of_quote_ends_a_text()
    {
        const string text = "a'b\u2018c\u2019d\u201Ae\u201Bf; exit 7 #";
        var program = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var result = CommandLineTool.Run(program, ["-NoProfile", "-Command", $"({NoidOperation.Quote(text)}).Length"]);
        Assert.Equal((0, text.Length.ToString()), (result.ExitCode, result.Output.Trim()));
    }

    /// <summary>Another user of the PC could hold it open. An undo that did nothing must never count as done.</summary>
    [Theory]
    [InlineData("exit 10", 10)]
    [InlineData("exit 0", 0)]
    [InlineData(null, 97)]
    public void A_script_that_cannot_be_opened_is_no_success(string? script, int code)
    {
        var file = Write("x.ps1", script ?? "exit 0");
        using var held = script is null ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None) : null;
        var program = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var command = $"& {NoidOperation.Quote(file)}; {NoidOperation.ExitWithItsCode}";
        Assert.Equal(code, CommandLineTool.Run(program, ["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", command]).ExitCode);
    }

    /// <summary>Everyone may make C:\NoIDPrivacy, and Stellwerk would tell the user to keep it.</summary>
    [Fact]
    public void What_a_copy_says_about_itself_is_only_shown_when_it_is_a_version()
    {
        Assert.Null(Noid.CopyIn(In("none")));
        Write(Noid.ScriptName, "");
        SetWriters(Folder, Account.Me, "S-1-5-11");     // every user, as in a folder at the top of the drive
        Assert.Null(Noid.CopyIn(Folder));
        SetWriters(Folder, Account.Me);
        Assert.Equal("?", Noid.CopyIn(Folder)?.Version);
        Write("VERSION", " 2.3.3\n");
        Assert.Equal("2.3.3", Noid.CopyIn(Folder)?.Version);
        Write("VERSION", "2.3.3\n\nImportant: run it again.");
        Assert.Equal("?", Noid.CopyIn(Folder)?.Version);
        Write("VERSION", new string('1', 1000));
        Assert.Equal("?", Noid.CopyIn(Folder)?.Version);
        using var held = new FileStream(In("VERSION"), FileMode.Create, FileAccess.Write, FileShare.None);
        Assert.Null(Record.Exception(() => Noid.CopyIn(Folder)));
    }

    /// <summary>Where the tests run, everybody may be allowed to change the temporary folder.</summary>
    static void SetWriters(string folder, params string[] users)
    {
        var rights = new DirectorySecurity();
        rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var user in users)
        {
            rights.AddAccessRule(new(new SecurityIdentifier(user), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }
        new DirectoryInfo(folder).SetAccessControl(rights);
    }

    /// <summary>A link can lead to another PC, and opening it would sign in there.</summary>
    [Fact]
    public void Links_in_a_copy_are_not_followed()
    {
        Write(@"copy\" + Noid.ScriptName, "");
        Write(@"elsewhere\Session_1\x", "");
        SetWriters(In("copy"), Account.Me);
        using (var link = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", In("copy", "Backups"), In("elsewhere")])
            {
                CreateNoWindow = true,
            })!) link.WaitForExit();
        Assert.True(LocalPath.IsLink(In("copy", "Backups")));
        Assert.Equal(0, Noid.CopyIn(In("copy"))?.Sessions);
        Directory.Delete(In("copy", "Backups"));
    }

    /// <summary>Whatever checksum the plan brings along: only the release that is written down in the source may run.</summary>
    [Fact]
    public void Apply_refuses_every_other_download()
    {
        var zip = Write("x.zip", "not what was published");
        AssertFails(Direction.Apply, "The noid-privacy download does not match its checksum.",
            ("zip", zip), ("sha", Checksum.OfFile(zip)), ("tag", "v0.0.0.0"));
    }

    [Fact]
    public void The_release_is_written_down_completely()
    {
        Assert.Matches("^[0-9a-f]{64}$", Noid.Release.Sha256);
        Assert.Equal($"NoIDPrivacy-{Noid.Release.Tag}.zip", Noid.Release.File);
    }

    static readonly GitHubRelease NeverInstalled = Noid.Release with { Tag = "v0.0.0.0" };

    static void AssertFails(Direction direction, string message, params (string Name, string Value)[] data)
    {
        var item = NoidOperation.Plan(NoidMode.Apply, Choices, "x.zip");
        foreach (var (name, value) in data) item.Data[name] = value;
        new StepRunner([new NoidOperation(NeverInstalled)]).Run(item, direction, NoObserver.Instance);
        Assert.Equal(message, item.Message);
        Assert.NotEqual(ItemStatus.Done, item.Status);
    }
}
