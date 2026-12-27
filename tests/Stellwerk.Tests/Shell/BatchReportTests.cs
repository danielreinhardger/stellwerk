using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class BatchReportTests
{
    [Theory]
    [InlineData("Change 4 services", "Changed 4 services")]
    [InlineData("Uninstall Get Help", "Uninstalled Get Help")]
    [InlineData("Update 11 programs", "Updated 11 programs")]
    [InlineData("Turn off telemetry", "Turned off telemetry")]
    [InlineData("Turn on printing", "Turned on printing")]
    [InlineData("Apply noid-privacy", "Applied noid-privacy")]
    [InlineData("Close programs after each start", "Done: Close programs after each start")]
    [InlineData("Changes", "Done: Changes")]
    public void The_title_of_a_change_is_told_in_the_past(string title, string past) => Assert.Equal(past, BatchReport.InThePast(title));

    [Theory]
    [InlineData("  [2026-12-27 20:29:22] [INFO] [Rollback] Completed backup for AntiAI", "Completed backup for AntiAI")]
    [InlineData("  [2026-12-27 20:29:14] [INFO] [Privacy] [GUI] Widgets removal : False", "Widgets removal : False")]
    [InlineData("[12:00:00] Update 5 programs", "[12:00:00] Update 5 programs")]
    [InlineData("  ===================", null)]
    [InlineData("  ", null)]
    public void The_message_shows_a_line_of_the_log_without_its_prefix(string line, string? shown) =>
        Assert.Equal(shown, LogLine.InShort(line));
}
