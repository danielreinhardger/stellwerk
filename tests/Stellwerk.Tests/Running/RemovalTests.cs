using System.Security.AccessControl;
using System.Security.Principal;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

/// <summary>What the installer asks before it removes the app.</summary>
public class RemovalTests : TemporaryFolder
{
    static ChangeSet Set(ItemStatus status, DateTime? undone = null) => new() { Undone = undone, Items = [new() { Status = status }] };

    [Fact]
    public void Nothing_is_asked_when_nothing_is_left_to_undo()
    {
        Assert.Null(Removal.Question(new([], [])));
        Assert.Null(Removal.Question(new([Set(ItemStatus.Undone, DateTime.Now), Set(ItemStatus.Failed)], [])));
    }

    [Fact]
    public void Changes_in_force_are_counted()
    {
        Assert.StartsWith("1 change is still in force, and only Stellwerk can undo it.", Removal.Question(new([Set(ItemStatus.Done)], [])));
        Assert.StartsWith("2 changes are still in force, and only Stellwerk can undo them.",
            Removal.Question(new([Set(ItemStatus.Done), Set(ItemStatus.Pending), Set(ItemStatus.Failed)], [])));
    }

    /// <summary>With Administrator protection, Windows runs the installer under another account than the user's.</summary>
    [Fact]
    public void The_records_of_every_user_count_once()
    {
        var (one, two) = (DataFolder.Of(In("one")), DataFolder.Of(In("two")));
        new Journal(one.Journal).Save(Set(ItemStatus.Done));
        new Journal(two.Journal).Save(Set(ItemStatus.Done));

        var history = Removal.Read([one, two, one, DataFolder.Of(In("never used it"))]);

        Assert.Equal(2, history.Sets.Count);
    }

    /// <summary>
    /// Administrator protection shows its own account the folder of the user under a second path, and nothing there says that it is a link.
    /// </summary>
    [Fact]
    public void The_same_records_under_another_path_count_once()
    {
        var (own, other) = (DataFolder.Of(In("own")), DataFolder.Of(In("other")));
        new Journal(own.Journal).Save(Set(ItemStatus.Done));
        File.WriteAllText(Path.Combine(own.Journal, "damaged.json"), "{");
        Directory.CreateDirectory(other.Journal);
        foreach (var record in Directory.GetFiles(own.Journal)) File.Copy(record, Path.Combine(other.Journal, Path.GetFileName(record)));

        var history = Removal.Read([own, other]);

        Assert.Equal((1, 1), (history.Sets.Count, history.Unreadable.Count));
    }

    /// <summary>Windows has accounts of its own whose folder nobody else may open. One of them made the installer ask every time.</summary>
    [Fact]
    public void Folders_that_this_account_may_not_open_are_left_out()
    {
        var (closed, own) = (In("closed"), In("own"));
        foreach (var home in new[] { closed, own }) Directory.CreateDirectory(DataFolder.Of(home).Journal);
        var folder = new DirectoryInfo(closed);
        var rights = folder.GetAccessControl();
        var nobody = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadAndExecute,
            InheritanceFlags.ContainerInherit, PropagationFlags.None, AccessControlType.Deny);
        rights.AddAccessRule(nobody);
        folder.SetAccessControl(rights);
        try { Assert.Equal([DataFolder.Of(own).Journal], Removal.FoldersIn([closed, own]).Select(f => f.Journal)); }
        finally
        {
            rights.RemoveAccessRule(nobody);
            folder.SetAccessControl(rights);
        }
    }

    /// <summary>Another user could put a file of many gigabytes there, and the removal would fail for everyone.</summary>
    [Fact]
    public void A_record_that_is_far_too_large_is_not_read()
    {
        Directory.CreateDirectory(In("journal"));
        using (var file = File.Create(In("journal", "x.json"))) file.SetLength(5 << 20);
        Assert.Equal([In("journal", "x.json")], new Journal(In("journal")).Read().Unreadable);
        Assert.EndsWith("Remove Stellwerk anyway?", Removal.QuestionWhenUnknown);

        var data = DataFolder.Of(In("full"));
        Directory.CreateDirectory(data.Journal);
        foreach (var name in new[] { "1.json", "2.json", "3.json" })
            using (var file = File.Create(Path.Combine(data.Journal, name))) file.SetLength(3 << 20);
        Assert.Equal([data.Journal], Removal.Read([data]).Unreadable);
    }

    [Fact]
    public void A_damaged_record_counts_because_nobody_knows() =>
        Assert.StartsWith("1 change is still in force", Removal.Question(new([], ["damaged.json"])));
}
