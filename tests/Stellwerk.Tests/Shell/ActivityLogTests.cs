using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Shell;

public class ActivityLogTests
{
    [Fact]
    public void The_oldest_lines_go_when_there_are_too_many()
    {
        var log = new ActivityLog(new SameThread());
        for (var n = 0; n <= 3000; n++) log.Write($"line {n}");
        Assert.Equal((3000, "line 1", "line 3000"), (log.Lines.Count, log.Lines[0].Text, log.Lines[^1].Text));
    }

    [Fact]
    public void The_same_text_twice_makes_two_different_lines()
    {
        var log = new ActivityLog(new SameThread());
        log.Write("  done");
        log.Write("  done");
        Assert.Equal(1, log.Lines.IndexOf(log.Lines[1]));       // otherwise the window scrolls to the first one
    }
}
