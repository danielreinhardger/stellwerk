using Stellwerk.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Home;
using Stellwerk.Shell;

namespace Stellwerk.Tests.Home;

/// <summary>Shows whatever the test wants to be running.</summary>
sealed class FakePc : IPcWatch
{
    public Func<Task<PcLook>> OnLook { get; set; } = () => Task.FromResult(Sample.Look());
    public int Looks { get; private set; }
    public int DeepLooksAskedFor { get; private set; }
    public int NotesSaved { get; private set; }

    public Task<PcLook> LookAsync()
    {
        Looks++;
        return OnLook();
    }

    public void LookDeeplyNext() => DeepLooksAskedFor++;
    public void SaveNotes() => NotesSaved++;
}

/// <summary>Stops nothing, but says so.</summary>
sealed class FakeStopper
{
    /// <summary>Why something still runs, by name.</summary>
    public Dictionary<string, string> Problems { get; } = [];
    public List<string> Asked { get; } = [];
    public Action OnStop { get; set; } = () => { };
    /// <summary>One of them is done, and the others are not yet.</summary>
    public Action<string> AfterEach { get; set; } = _ => { };

    public Task<IReadOnlyList<StopResult>> StopAsync(IReadOnlyCollection<RunningItem> items, Action<StopResult> done)
    {
        Asked.AddRange(items.Select(i => i.Name));
        OnStop();
        List<StopResult> results = [.. items.Select(i => new StopResult(i, Problems.GetValueOrDefault(i.Name)))];
        foreach (var result in results)
        {
            done(result);
            AfterEach(result.Item.Name);
        }
        return Task.FromResult<IReadOnlyList<StopResult>>(results);
    }
}

static class Sample
{
    public const long Megabyte = 1 << 20, Gigabyte = 1 << 30;

    public static RunningItem Service(string name, RunState state = RunState.Idle, long memory = 20 * Megabyte) => new()
    {
        Id = RunningItem.IdOfService(name),
        Service = name,
        Name = name,
        State = state,
        Processes = [Process(name, memory)],
        What = $"{name} does something.",
        Back = "It comes back.",
    };

    public static RunningItem Program(string name, RunState state = RunState.Unknown, ProgramRule? rule = null) => new()
    {
        Id = RunningItem.IdOfProgram(name, rule),
        Name = name,
        State = state,
        Processes = [Process(name, 30 * Megabyte)],
        Rule = rule,
        What = "Part of something",
        File = $@"C:\{name}.exe",
    };

    public static ProgramRule Rule(string name, bool isApp) => new(name, name, "Does something.", "It comes back.", App: isApp);

    static readonly PcLoad Load =
        new(Processes: 300, Threads: 4000, Handles: 150_000, Services: 90, new(Used: 8 * Gigabyte, Total: 32 * Gigabyte));

    public static PcLook Look(params RunningItem[] items) => new(
        new Scan(items, Load, Forecast.None),
        new CpuState(Load: 0.25, GHz: 4, DeepSleep: 0.5, Watts: 60),
        CanSleepDeeply: true);

    static ProcessEntry Process(string name, long memory) =>
        new(Pid: 2, Parent: 0, name + ".exe", DateTime.Now.AddMinutes(-5), CpuMs: 0, memory, IoBytes: 0, Session: 1,
            Threads: 700, Handles: 1500);
}
