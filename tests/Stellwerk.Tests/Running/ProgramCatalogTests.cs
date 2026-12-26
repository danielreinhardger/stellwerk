using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class ProgramCatalogTests
{
    /// <summary>Programs that run all kinds of things, so the name alone says nothing.</summary>
    static readonly string[] Hosts = ["python", "node", "uv", "MSBuild"];

    [Fact]
    public void Explains_every_program() => Assert.All(ProgramCatalog.Rules, rule =>
    {
        Assert.False(string.IsNullOrEmpty(rule.Name));
        Assert.False(string.IsNullOrEmpty(rule.What));
        Assert.False(string.IsNullOrEmpty(rule.Back));
    });

    [Fact]
    public void Hosts_only_count_as_leftovers_with_the_right_command_line()
    {
        var hosts = ProgramCatalog.Rules.Where(r => Hosts.Contains(r.Process)).ToList();
        Assert.Equal(Hosts.Order(), hosts.Select(r => r.Process).Order());
        Assert.All(hosts, rule =>
        {
            Assert.True(rule.Leftover);
            Assert.NotNull(rule.CommandLine);
        });
    }

    [Theory]
    [InlineData(@"python C:\tools\some-mcp\server.py", true)]
    [InlineData("node mcp_server.js", true)]
    [InlineData("node MCP", true)]
    [InlineData(@"python C:\Users\McPherson\backup.py", false)]
    [InlineData(@"python C:\Users\McPherson\mcp\server.py", true)]
    [InlineData("python xmcp", false)]
    [InlineData(null, false)]
    public void Looks_for_whole_words_in_a_command_line(string? commandLine, bool fits) =>
        Assert.Equal(fits, new ProgramRule("python", "Tool server", "", "", CommandLine: "mcp").Fits(commandLine));

    [Fact]
    public void Hosts_of_all_kinds_of_things_are_not_stopped_without_a_question() =>
        Assert.All(ProgramCatalog.Rules.Where(r => r.CommandLine == "mcp"), rule => Assert.True(rule.Ask));

    [Theory]
    [InlineData("STEAM.exe", true)]
    [InlineData("steamservice.exe", false)]
    [InlineData("steam.old.exe", false)]
    public void Knows_a_program_by_its_file_name(string name, bool isSteam) =>
        Assert.Equal(isSteam, new ProgramRule("steam", "Steam", "", "").IsFor(Sample.Process(11, 0, name)));
}
