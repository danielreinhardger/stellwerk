using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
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
        Assert.Equal([In("Backups", "Session_1")], Noid.SessionsOf(Folder));
    }

    /// <summary>When the window was closed or the power failed, nobody noted which backup belongs to the run.</summary>
    [Fact]
    public void The_backup_of_an_interrupted_run_is_the_first_one_after_its_start()
    {
        var start = new DateTime(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);
        foreach (var (name, minutes) in new[] { ("Session_later", 60), ("Session_before", -1), ("Session_mine", 2) })
        {
            Write($@"Backups\{name}\x.json", "");
            Directory.SetCreationTimeUtc(In("Backups", name), start.AddMinutes(minutes));
        }
        Assert.Equal(In("Backups", "Session_mine"), Noid.BackupSince(start, [Folder]));
        Assert.Null(Noid.BackupSince(start.AddHours(2), [Folder]));

        var item = NoidOperation.Plan(NoidMode.Apply, Choices, "x.zip");
        new NoidOperation().Prepare([item]);
        Assert.InRange(DateTime.Parse(item.Data["start"]).ToUniversalTime(), DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
    }

    /// <summary>The plan comes from a program without rights, so the helper must not run a script from just anywhere.</summary>
    [Fact]
    public void Undo_refuses_a_backup_outside_its_own_folder()
    {
        Write(@"Backups\Session_1\x.json", "");
        AssertFails(Direction.Undo, "noid-privacy has no backup of this run.", ("session", In("Backups", "Session_1")));
        AssertFails(Direction.Undo, "noid-privacy has no backup of this run.");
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
