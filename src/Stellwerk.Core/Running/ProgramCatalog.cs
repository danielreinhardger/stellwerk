using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>A background program Stellwerk knows.</summary>
/// <param name="Process">Its file name without ".exe".</param>
/// <param name="Back">When it returns.</param>
/// <param name="Quit">Arguments that make it end cleanly.</param>
/// <param name="Leftover">Only counts as unused when the program that started it is gone.</param>
/// <param name="CommandLine">Only meant when this word is in its command line.</param>
/// <param name="UsedWith">Programs that need it while they run.</param>
/// <param name="App">Something people open themselves, so they may want to start it again.</param>
/// <param name="Ask">Someone may have started it on purpose, so it is never stopped along with others without a question.</param>
/// <param name="Standalone">Counts for itself and not for the service or program that started it.</param>
/// <param name="ForTouch">Only meant on a PC without a touch screen or a pen. With one, people need it.</param>
public sealed record ProgramRule(string Process, string Name, string What, string Back, string? Quit = null, bool Leftover = false,
    string? CommandLine = null, string? Glyph = null, string[]? UsedWith = null, string? Picture = null, bool App = false,
    bool Standalone = false, bool Ask = false, bool ForTouch = false)
{
    public bool IsFor(ProcessEntry process) => process.Is(Process);

    /// <summary>"mcp" is a word in "some-mcp_server.py", but not in a path of someone called McPherson.</summary>
    public bool Fits(string? commandLine)
    {
        if (CommandLine is null) return true;
        if (commandLine is null) return false;
        for (var at = 0; (at = commandLine.IndexOf(CommandLine, at, StringComparison.OrdinalIgnoreCase)) >= 0; at++)
            if (!IsLetter(at - 1) && !IsLetter(at + CommandLine.Length)) return true;
        return false;

        bool IsLetter(int at) => at >= 0 && at < commandLine.Length && char.IsAsciiLetter(commandLine[at]);
    }
}

public static class ProgramCatalog
{
    public static IReadOnlyList<ProgramRule> Rules { get; } = Json.Resource("background.json", RunningJson.Default.ListProgramRule);
}
