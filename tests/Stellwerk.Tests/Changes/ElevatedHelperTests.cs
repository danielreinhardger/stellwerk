using System.Security.AccessControl;
using System.Security.Principal;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Changes;

/// <summary>The helper's side of the hand-over, without administrator rights.</summary>
public class ElevatedHelperTests : TemporaryFolder
{
    const int Finished = 0, PlanWasChanged = 3;

    readonly FakeOperation _operation = new() { State = { ["a"] = "1", ["b"] = "1" }, Broken = { "b" }, Protected = { "a", "b" } };

    const string OneRun = "0123456789abcdef0123456789abcdef";

    string WritePlan(params ChangeItem[] items) => Write(OneRun + ".json", Text(items));
    static string Text(params ChangeItem[] items) => Json.Write(new() { Items = [.. items] }, ChangesJson.Default.ChangeSet);

    static ChangeItem Item(string target)
    {
        var item = FakeOperation.Plan(target, "2");
        item.Before = "1";
        return item;
    }

    int Run(Direction direction, string plan, string? checksum = null) =>
        ElevatedHelper.Run(direction, plan, checksum ?? Checksum.OfFile(plan), [_operation], In("answers"));

    ChangeSet Result => Json.Read(File.ReadAllText(In("answers", OneRun, "result.json")), ChangesJson.Default.ChangeSet);

    [Fact]
    public void Helper_runs_the_plan_and_reports_back()
    {
        var plan = WritePlan(Item("a"), Item("b"));
        Assert.Equal(Finished, Run(Direction.Apply, plan));
        Assert.Equal(("2", "1"), (_operation.State["a"], _operation.State["b"]));

        Assert.Equal([ItemStatus.Done, ItemStatus.Failed], Result.Items.Select(i => i.Status));
        Assert.Contains("Applying: a", File.ReadAllText(In("answers", OneRun, "log.txt")));
        Assert.Equal([plan], Directory.GetFiles(Folder));       // nothing is written next to the plan, where others could redirect it
    }

    [Fact]
    public void Helper_undoes_too()
    {
        _operation.State["a"] = "2";
        var plan = WritePlan(Item("a"));
        Assert.Equal(Finished, Run(Direction.Undo, plan));
        Assert.Equal("1", _operation.State["a"]);
        Assert.Equal(ItemStatus.Undone, Result.Items[0].Status);
    }

    [Fact]
    public void Helper_refuses_what_needs_no_administrator_rights()
    {
        var plan = WritePlan(Item("smuggled"), Item("a"));
        Assert.Equal(Finished, Run(Direction.Apply, plan));
        Assert.Equal(["apply a"], _operation.Calls);
        Assert.Equal((ItemStatus.Failed, "This needs no administrator rights, so it was refused."),
            (Result.Items[0].Status, Result.Items[0].Message));
    }

    [Fact]
    public void Old_answers_are_forgotten()
    {
        var (old, recent) = (Write(@"answers\old\log.txt", ""), Write(@"answers\recent\log.txt", ""));
        var first = Write(@"answers\plan.json.log", "");        // as version 0.1 kept them
        Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(old)!, DateTime.UtcNow.AddDays(-2));
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddDays(-2));
        Run(Direction.Apply, WritePlan(Item("a")));
        Assert.Equal((false, false, true), (File.Exists(old), File.Exists(first), File.Exists(recent)));
    }

    /// <summary>Other users could open the answers of version 0.1, and with that they could have stopped every change.</summary>
    [Fact]
    public void An_old_answer_that_someone_holds_open_stops_nothing()
    {
        var old = Write(@"answers\plan.json.log", "");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));
        using var held = new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal(Finished, Run(Direction.Apply, WritePlan(Item("a"))));
        Assert.Equal("2", _operation.State["a"]);
    }

    /// <summary>GitHub runs the tests with administrator rights, and only then the helper sets rights on the folder.</summary>
    [Fact]
    public void Only_whoever_asked_can_read_the_answer()
    {
        if (!Account.IsAdmin) return;
        Run(Direction.Apply, WritePlan(Item("a")));
        var rights = new DirectoryInfo(In("answers", OneRun)).GetAccessControl();
        Assert.True(rights.AreAccessRulesProtected);
        var writers = rights.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Where(r => r.FileSystemRights.HasFlag(FileSystemRights.WriteData)).Select(r => r.IdentityReference.Value).Order();
        Assert.Equal(["S-1-5-18", "S-1-5-32-544"], writers);       // Windows and administrators
    }

    /// <summary>The name of the plan becomes the name of a folder that gets rights of its own.</summary>
    [Theory]
    [InlineData("...json")]         // without its ending, this is the folder above
    [InlineData(".json")]
    [InlineData("app.json")]
    public void A_plan_only_gets_a_folder_of_its_own(string name)
    {
        var plan = Write(name, Text(Item("a")));
        Assert.Throws<InvalidOperationException>(() => Run(Direction.Apply, plan));
        Assert.Equal("1", _operation.State["a"]);
        Assert.False(Directory.Exists(In("answers")));
    }

    [Fact]
    public void The_folder_of_an_earlier_run_is_not_used_again()
    {
        Assert.Equal(Finished, Run(Direction.Apply, WritePlan(Item("a"))));
        Assert.Throws<InvalidOperationException>(() => Run(Direction.Undo, WritePlan(Item("a"))));
    }

    [Fact]
    public void A_plan_on_another_PC_is_not_opened() =>
        Assert.Throws<InvalidOperationException>(() => Run(Direction.Apply, @"\\server\share\plan.json", "x"));

    [Fact]
    public void Helper_refuses_a_plan_that_was_changed_after_the_approval()
    {
        var plan = WritePlan(Item("a"));
        var approved = Checksum.OfFile(plan);
        File.AppendAllText(plan, " ");
        Assert.Equal(PlanWasChanged, Run(Direction.Apply, plan, approved));
        Assert.Equal("1", _operation.State["a"]);
        Assert.False(Directory.Exists(In("answers")));
    }

    [Fact]
    public void Command_line_carries_the_checksum_of_the_plan()
    {
        var plan = WritePlan(Item("a"));
        Assert.Equal([ElevatedHelper.Switch, "Undo", plan, "abc"], ElevatedHelper.Arguments(Direction.Undo, plan, "abc"));
    }

    [Fact]
    public void The_window_follows_the_log_line_by_line()
    {
        var file = In("run.log");
        var tail = new LogTail(file);
        var shown = new List<string>();
        tail.Pump(shown.Add);       // the helper has not started yet
        Assert.Empty(shown);

        using var log = new LogFile(file);
        log.Log("Applying: ü → a");
        tail.Pump(shown.Add);
        log.Log("  done");
        tail.Pump(shown.Add);
        tail.Pump(shown.Add);
        Assert.Equal(["Applying: ü → a", "  done"], shown);
    }

    [Fact]
    public void A_log_that_cannot_be_read_does_not_end_the_wait()
    {
        var file = Write("run.log", "one\r\n");
        var shown = new List<string>();
        var tail = new LogTail(file);
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) tail.Pump(shown.Add);
        Assert.Empty(shown);
        tail.Pump(shown.Add);
        Assert.Equal(["one"], shown);
    }

    [Fact]
    public void A_line_that_is_still_being_written_is_shown_when_it_is_complete()
    {
        var file = Write("run.log", "one\r\ntw");
        var tail = new LogTail(file);
        var shown = new List<string>();
        tail.Pump(shown.Add);
        Assert.Equal(["one"], shown);
        File.AppendAllText(file, "o\r\n");
        tail.Pump(shown.Add);
        Assert.Equal(["one", "two"], shown);
    }
}
