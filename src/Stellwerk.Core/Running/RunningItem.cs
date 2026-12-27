using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

public enum RunState
{
    /// <summary>Nothing uses it and it does nothing.</summary>
    Idle,
    /// <summary>Another program uses it, or it is busy itself.</summary>
    InUse,
    /// <summary>It refuses to stop, or something would go wrong.</summary>
    Fixed,
    /// <summary>Not on Stellwerk's list, so only the user can judge.</summary>
    Unknown,
}

/// <summary>The program that uses something.</summary>
public sealed record User(string Name, string? Path)
{
    /// <param name="path">Null when Windows does not tell.</param>
    public static User Of(ProcessEntry process, string? path) => new(ProgramFile.NameOf(path) ?? process.Program, path);
}

/// <summary>Something that runs in the background: a service or a program without a window.</summary>
public sealed record RunningItem
{
    /// <summary>Also the key in the usage notes, so it has to stay the same between two starts of Stellwerk.</summary>
    public required string Id { get; init; }
    /// <summary>Its key in <see cref="Closable"/>, wherever it is installed. Null when Stellwerk must not close it by itself.</summary>
    public string? Key { get; init; }
    public required string Name { get; init; }
    public required RunState State { get; init; }
    /// <summary>Every process that belongs to it.</summary>
    public required IReadOnlyList<ProcessEntry> Processes { get; init; }

    /// <summary>Set for services only.</summary>
    public string? Service { get; init; }
    public bool IsService => Service is not null;
    /// <summary>
    /// How many other services run in the same process. It only ends when all of them stop, so what it takes does not count for this one.
    /// </summary>
    public int SharedWith { get; init; }
    /// <summary>Set for programs that are on Stellwerk's list.</summary>
    public ProgramRule? Rule { get; init; }

    /// <summary>It does not come back by itself, or someone may have started it on purpose.</summary>
    public bool AsksFirst => Rule is { App: true } or { Ask: true };

    /// <summary>Why it is left alone, as a sentence. Null when it refuses to stop, or when it can be stopped.</summary>
    public string? Stays { get; init; }

    /// <summary>What it is for.</summary>
    public string What { get; init; } = "";
    /// <summary>When it returns after it was stopped.</summary>
    public string Back { get; init; } = "";
    /// <summary>Who uses it, if another program does.</summary>
    public User? By { get; init; }
    /// <summary>The program file. Not set for services.</summary>
    public string? File { get; init; }
    public string? Glyph { get; init; }
    public string? Picture { get; init; }
    /// <summary>How often per second it runs for a moment. Each time can wake a sleeping CPU core.</summary>
    public double Wakes { get; init; }

    public long Memory => SharedWith > 0 ? 0 : Processes.Sum(p => p.Memory);
    public int Threads => SharedWith > 0 ? 0 : Processes.Sum(p => p.Threads);
    public int Handles => SharedWith > 0 ? 0 : Processes.Sum(p => p.Handles);
    public DateTime Since => Processes.Min(p => p.Created);

    /// <summary>Why it cannot be stopped, as a sentence. Null when it can.</summary>
    public string? Why => State switch
    {
        RunState.Fixed => Stays ?? "Refuses to stop. It ends at the next restart.",
        RunState.InUse when By is not null => $"Used by {By.Name}",
        RunState.InUse => "Working right now",
        _ => null,
    };

    public static string IdOfService(string name) => "svc:" + name;
    public static string IdOfProgram(string path, ProgramRule? rule) => "app:" + path.ToLowerInvariant() + rule?.CommandLine;
}
