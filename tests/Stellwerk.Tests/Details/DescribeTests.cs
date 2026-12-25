using System.IO;
using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Details;

namespace Stellwerk.Tests.Details;

public sealed class DescribeTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "StellwerkTest-" + Guid.NewGuid());
    readonly Journal _journal;
    readonly UsageLog _usage;

    public DescribeTests()
    {
        _journal = new(_folder);
        _usage = new(Path.Combine(_folder, "usage.json"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    static RunningItem Item(RunState state = RunState.Idle, User? by = null, long cpuMs = 0, double wakes = 0) => new()
    {
        Id = "app:test",
        Name = "Test",
        State = state,
        Processes = [new(1, 0, "test.exe", DateTime.Now, cpuMs, Memory: 0, IoBytes: 0, Session: 1)],
        By = by,
        Wakes = wakes,
    };

    [Fact]
    public void Facts_without_an_answer_are_left_out()
    {
        var facts = new FactSheet { { "A", "yes" }, { "B", null }, { "C", "" } };
        Assert.Equal([new Fact("A", "yes")], facts);
    }

    [Fact]
    public void A_file_tells_its_maker_and_version_if_it_can()
    {
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        Assert.StartsWith(notepad + "\nMicrosoft Corporation, version ", Describe.File(notepad));
        Assert.Equal(@"C:\no\such.exe", Describe.File(@"C:\no\such.exe"));
    }

    [Theory]
    [InlineData(50, 0.4, "Less than 0.1 seconds", "less than once")]
    [InlineData(300_000, 1.4, "5 minutes", "about once")]
    [InlineData(120_000, 23.6, "2 minutes", "about 24 times")]
    public void Activity_is_told_in_words(long cpuMs, double wakes, string time, string often) =>
        Assert.Equal($"{time} of CPU time since it started. Right now it wakes up {often} a second.",
            Describe.Activity(Item(cpuMs: cpuMs, wakes: wakes)));

    [Fact]
    public void Below_two_minutes_CPU_time_is_told_in_seconds() =>
        Assert.StartsWith($"{119.0:0.0} seconds of CPU time", Describe.Activity(Item(cpuMs: 119_000)));

    [Fact]
    public void Present_use_names_the_program_or_the_entry_itself()
    {
        Assert.Null(Describe.UsedNow(null));
        Assert.Null(Describe.UsedNow(Item(RunState.Idle)));
        Assert.Equal("It is working on its own", Describe.UsedNow(Item(RunState.InUse)));
        Assert.Equal("a connected VPN", Describe.UsedNow(Item(RunState.InUse, new("a connected VPN", null))));
        Assert.Equal("Scan\nC:\\scan.exe", Describe.UsedNow(Item(RunState.InUse, new("Scan", @"C:\scan.exe"))));
    }

    [Fact]
    public void Without_notes_it_says_since_when_someone_watched()
    {
        Assert.Equal($"Not seen yet. Stellwerk has watched since {Format.When(_usage.Since)}, but only while it is open.",
            Describe.UsedBefore(_usage, "app:test", Item()));
        Assert.Null(Describe.UsedBefore(_usage, "app:test", Item(RunState.InUse)));
    }

    [Fact]
    public void Past_use_is_listed_newest_first_and_at_most_four_times()
    {
        var now = DateTime.Now;
        foreach (var hours in new[] { 9, 8, 7, 6 }) _usage.Seen("app:test", "Old", @"C:\old.exe", now.AddHours(-hours));
        _usage.Seen("app:test", "", null, now.AddHours(-2));
        _usage.Seen("app:test", "", null, now.AddHours(-2).AddMinutes(2));

        var lines = Describe.UsedBefore(_usage, "app:test", Item())!.Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.Equal($"{Format.When(now.AddHours(-2))}, for 2 minutes: worked on its own", lines[0]);
        Assert.Equal($"{Format.When(now.AddHours(-6))}: Old (C:\\old.exe)", lines[1]);
    }

    [Fact]
    public void Present_use_is_not_repeated_as_past_use()
    {
        _usage.Seen("app:test", "Scan", null, DateTime.Now);
        Assert.Null(Describe.UsedBefore(_usage, "app:test", Item(RunState.InUse)));
        Assert.EndsWith(": Scan", Describe.UsedBefore(_usage, "app:test", Item(RunState.Idle)));
    }

    [Theory]
    [InlineData("service", ItemStatus.Done, "Manual", "Automatic → Manual")]
    [InlineData("service", ItemStatus.Undone, "Manual", "Automatic → Manual, undone since")]
    [InlineData("winget", ItemStatus.Failed, "", "Uninstalled. Did not work: It is running.")]
    [InlineData("setting", ItemStatus.Done, "[]", "Set")]
    public void The_last_change_tells_what_became_of_it(string operation, ItemStatus status, string after, string text)
    {
        var item = new ChangeItem
        {
            Op = operation,
            Target = "Fax",
            Before = "Automatic",
            After = after,
            Status = status,
            Message = status == ItemStatus.Failed ? "It is running." : null,
        };
        var set = new ChangeSet { Items = [item] };
        _journal.Save(set);
        Assert.Equal($"{Format.When(set.Time)}: {text}", Describe.LastChange(_journal, operation, "FAX"));
        Assert.Null(Describe.LastChange(_journal, operation, "Other"));
    }
}
