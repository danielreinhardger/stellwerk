using Stellwerk.Core.Apps;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>What has to be asked about a process beyond the process list.</summary>
public interface IProgramFacts
{
    /// <summary>Null when Windows does not tell, which means it runs with more rights.</summary>
    string? PathOf(ProcessEntry process);
    string? CommandLineOf(ProcessEntry process);
    /// <summary>Where a program comes from, so the user can recognise it.</summary>
    string OriginOf(string path);
    /// <summary>Whether this PC has a touch screen or a pen.</summary>
    bool HasTouch { get; }
}

/// <summary>Asks once per process, because none of this changes while it runs.</summary>
public sealed class ProgramFacts : IProgramFacts
{
    sealed record Answer(DateTime Created, Lazy<string?> Path, Lazy<string?> CommandLine);

    readonly Dictionary<int, Answer> _answers = [];
    readonly Dictionary<string, string> _origins = [];

    public string? PathOf(ProcessEntry process) => About(process).Path.Value;
    public string? CommandLineOf(ProcessEntry process) => About(process).CommandLine.Value;
    public bool HasTouch => TouchInput.IsThere;     // a screen can be plugged in at any time

    /// <summary>Drops what is known about processes that have ended.</summary>
    public void Forget(ProcessTable running)
    {
        foreach (var pid in _answers.Keys.Where(pid => running.Find(pid) is null).ToList()) _answers.Remove(pid);
    }

    Answer About(ProcessEntry process)
    {
        if (_answers.GetValueOrDefault(process.Pid) is { } known && known.Created == process.Created) return known;
        var pid = process.Pid;
        return _answers[pid] = new(process.Created, new(() => ProcessDetails.PathOf(pid)), new(() => ProcessDetails.CommandLineOf(pid)));
    }

    public string OriginOf(string path)
    {
        if (_origins.TryGetValue(path, out var known)) return known;
        return _origins[path] = StorePackage.OfFile(path) is { } package
            ? "Part of " + (StoreApps.DisplayName(package.Family) ?? package.Name)
            : Path.GetDirectoryName(path)!;
    }
}
