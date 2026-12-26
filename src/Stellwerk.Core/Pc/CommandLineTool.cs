using System.Diagnostics;
using System.Text;

namespace Stellwerk.Core.Pc;

public sealed record ToolResult(int ExitCode, string Output);

/// <summary>Runs a console program without a window and collects what it writes.</summary>
public static class CommandLineTool
{
    static readonly TimeSpan Patience = TimeSpan.FromMinutes(60);

    /// <param name="onLine">Gets every line with text as it arrives, from a background thread.</param>
    /// <param name="environment">All of its variables. Null = those of this program.</param>
    public static ToolResult Run(string program, IEnumerable<string> arguments, Action<string>? onLine = null,
        IReadOnlyDictionary<string, string>? environment = null, string? folder = null)
    {
        using var process = new Process { StartInfo = Setup(program, arguments, environment, folder) };
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => Take(e.Data);
        process.ErrorDataReceived += (_, e) => Take(e.Data);

        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(Patience))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{Path.GetFileName(program)} did not finish within {Patience.TotalMinutes:0} minutes.");
        }
        process.WaitForExit();      // without a time limit it also waits for the rest of the output
        return new(process.ExitCode, output.ToString());

        void Take(string? line)
        {
            if (line is null) return;
            lock (output) output.AppendLine(line);
            if (!string.IsNullOrWhiteSpace(line)) onLine?.Invoke(line);
        }
    }

    static ProcessStartInfo Setup(string program, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment, string? folder)
    {
        var setup = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = folder ?? Environment.SystemDirectory,
        };
        foreach (var argument in arguments) setup.ArgumentList.Add(argument);
        if (environment is null) return setup;
        setup.Environment.Clear();
        foreach (var (name, value) in environment) setup.Environment[name] = value;
        return setup;
    }
}
