using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class CommandLineToolTests
{
    static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public void Returns_the_exit_code_and_everything_that_was_written()
    {
        var lines = new List<string>();
        var result = CommandLineTool.Run(Cmd, ["/d", "/c", "echo one& echo.& echo two>&2& exit 3"], line =>
        {
            lock (lines) lines.Add(line.Trim());
        });
        Assert.Equal(3, result.ExitCode);
        Assert.Equal(["one", "two"], lines.Order());        // empty lines are left out
        Assert.Contains("one", result.Output);
        Assert.Contains("two", result.Output);
    }

    [Fact]
    public void Hands_over_folder_and_environment()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var environment = new Dictionary<string, string> { ["STELLWERK_TEST"] = "handed over" };
        var result = CommandLineTool.Run(Cmd, ["/d", "/c", "cd& echo %STELLWERK_TEST%"], environment: environment, folder: folder);
        var lines = result.Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal([folder, "handed over"], lines, StringComparer.OrdinalIgnoreCase);
    }
}
