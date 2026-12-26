using Stellwerk.Core.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

/// <summary>Which backup belongs to which run. Restoring another one would undo what someone else did.</summary>
public class NoidRunsTests : TemporaryFolder
{
    const string Me = "S-1-5-21-1", SomebodyElse = "S-1-5-21-2", Modules = "Privacy,DNS";
    const string First = "2026-12-25T08:00:00.0000000Z", Second = "2026-12-25T09:00:00.0000000Z";

    NoidRuns Runs => new(In("runs"));
    readonly List<string> _backups = [];

    string Backup(string name)
    {
        var folder = Directory.CreateDirectory(In("Backups", "Session_" + name)).FullName;
        _backups.Add(folder);
        return folder;
    }

    string? Find(string? id, string? noted = null, string user = Me, string modules = Modules) =>
        Runs.BackupOf(id, user, modules, noted, _backups);

    [Fact]
    public void A_finished_run_has_exactly_its_own_backup()
    {
        var run = Runs.Begin(First, Me, Modules, []);
        var mine = Backup("mine");
        Runs.Finish(First, run, mine);
        var other = Backup("other");

        Assert.Equal(mine, Find(First));
        Assert.Equal(mine, Find(First, noted: mine.ToUpperInvariant()));
        Assert.Null(Find(First, noted: other));
        Assert.Null(Find(First, user: SomebodyElse));
        Assert.Null(Find(First, modules: "ASR"));       // the history would name other modules than it restores
        Assert.Null(Find(Second, noted: mine));         // a record that is not its own
    }

    [Fact]
    public void An_interrupted_run_only_gets_what_was_made_before_the_next_one()
    {
        var old = Backup("old");
        Runs.Begin(First, Me, Modules, [old]);
        Assert.Null(Find(First));       // it ended before there was one
        Thread.Sleep(50);
        var mine = Backup("mine");
        Assert.Equal(mine, Find(First));
        Assert.Null(Find(Second, noted: mine));     // a record that is not its own

        Thread.Sleep(50);
        var next = Runs.Begin(Second, SomebodyElse, Modules, [old, mine]);
        Thread.Sleep(50);
        var theirs = Backup("theirs");
        Runs.Finish(Second, next, theirs);
        Assert.Equal(mine, Find(First));
        Directory.Delete(mine);
        _backups.Remove(mine);
        Assert.Null(Find(First));
    }

    [Fact]
    public void A_run_that_ended_without_a_backup_has_none()
    {
        Runs.Finish(First, Runs.Begin(First, Me, Modules, []), backup: null);
        Backup("later");
        Assert.Null(Find(First));
    }

    /// <summary>Version 0.1 kept no notes of its own.</summary>
    [Fact]
    public void Backups_of_the_first_version_can_still_be_restored()
    {
        var old = Backup("old");
        Assert.Equal(old, Find(First, noted: old));
        Assert.Null(Find(First));
        Assert.Null(Find(First, noted: In("Backups", "Session_none")));
    }

    [Fact]
    public void An_id_that_is_no_time_never_becomes_a_file_name() =>
        Assert.Throws<InvalidOperationException>(() => Runs.Begin(@"..\..\x", Me, Modules, []));
}
