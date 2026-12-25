using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class UsageLogTests : TemporaryFolder
{
    const string Scanner = "svc:StiSvc", Program = @"C:\scan.exe";
    static readonly DateTime Yesterday = DateTime.Now.AddDays(-1);

    string Notes => In("usage.json");

    [Fact]
    public void Looks_shortly_after_each_other_are_one_use()
    {
        var log = new UsageLog(Notes);
        foreach (var minute in new[] { 0, 2, 60 }) log.Seen(Scanner, "Scan", Program, Yesterday.AddMinutes(minute));
        Use[] expected =
        [
            new("Scan", Program, Yesterday.AddHours(1), Yesterday.AddHours(1)),
            new("Scan", Program, Yesterday, Yesterday.AddMinutes(2)),
        ];
        Assert.Equal(expected, log.Of(Scanner));
        log.Save(now: true);
        Assert.Equal(expected, new UsageLog(Notes).Of(Scanner));
        Assert.Empty(log.Of("never"));
    }

    [Fact]
    public void Only_the_newest_uses_are_kept()
    {
        var log = new UsageLog(Notes);
        for (var n = 0; n < 9; n++) log.Seen(Scanner, $"p{n}", null, Yesterday.AddMinutes(n));
        log.Save(now: true);
        Assert.Equal(["p8", "p7", "p6", "p5", "p4", "p3", "p2", "p1"], new UsageLog(Notes).Of(Scanner).Select(u => u.By));
    }

    [Fact]
    public void Damaged_notes_start_over()
    {
        Write("usage.json", "{ nope");
        Assert.Empty(new UsageLog(Notes).Of(Scanner));
    }

    [Fact]
    public void Notes_are_written_at_most_once_a_minute()
    {
        var log = new UsageLog(Notes);
        log.Seen(Scanner, "first", null, Yesterday);
        log.Save();
        log.Seen(Scanner, "second", null, Yesterday.AddHours(1));
        log.Save();
        Assert.Equal(["first"], new UsageLog(Notes).Of(Scanner).Select(u => u.By));
        log.Save(now: true);
        Assert.Equal(["second", "first"], new UsageLog(Notes).Of(Scanner).Select(u => u.By));
    }

    [Fact]
    public void Notes_of_older_versions_can_still_be_read()
    {
        Write("usage.json", """
            {
              "Since": "2026-12-25T08:31:40.3682853Z",
              "Uses": {
                "svc:StiSvc": [
                  {
                    "By": "Windows Scan",
                    "Path": "C:\\Apps\\Scan.exe",
                    "First": "2026-12-25T08:31:40.3682853Z",
                    "Last": "2026-12-25T08:33:40.3682853Z"
                  }
                ]
              }
            }
            """);
        var log = new UsageLog(Notes);
        var since = new DateTime(2026, 12, 25, 8, 31, 40, DateTimeKind.Utc).AddTicks(3682853);
        Assert.Equal(since, log.Since);
        Assert.Equal([new Use("Windows Scan", @"C:\Apps\Scan.exe", since, since.AddMinutes(2))], log.Of(Scanner));
    }
}
