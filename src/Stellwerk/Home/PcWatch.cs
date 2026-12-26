using System.Diagnostics;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;

namespace Stellwerk.Home;

/// <param name="Cpu">Null when Windows has no values.</param>
/// <param name="CanSleepDeeply">False when the BIOS offers only the lightest sleep state.</param>
public sealed record PcLook(Scan Scan, CpuState? Cpu, bool CanSleepDeeply);

/// <summary>Looks at the PC for Home. Tests hand in made-up looks instead.</summary>
public interface IPcWatch
{
    /// <summary>One look at a time.</summary>
    Task<PcLook> LookAsync();

    /// <summary>The next look also finds out again who uses each service.</summary>
    void LookDeeplyNext();

    void SaveNotes();
}

/// <summary>Owns what has to stay the same from look to look, because activity and CPU load are the difference between two.</summary>
public sealed class PcWatch(UsageLog usage, bool isManaged = false) : IPcWatch
{
    static readonly TimeSpan BetweenDeepLooks = TimeSpan.FromSeconds(30), PauseForActivity = TimeSpan.FromMilliseconds(700);

    readonly RunningScanner _scanner = new(usage, isManaged);
    CpuMeter? _cpu;
    Task? _firstLook;
    bool _canSleepDeeply = true;
    DateTime _lastDeepLook;

    /// <summary>
    /// Takes the first look, in the background. Everything Home shows is the difference between two looks, so the sooner this begins, the
    /// sooner there is something to see. The program calls it before it makes the window, which takes a while itself.
    /// </summary>
    public void Begin() => _firstLook ??= Task.Run(LookFirstAsync);

    public async Task<PcLook> LookAsync()
    {
        Begin();
        try { await _firstLook!; }
        catch (Exception)
        {
            _firstLook = null;      // the next look tries again
            throw;
        }
        var isDeep = DateTime.UtcNow - _lastDeepLook > BetweenDeepLooks;
        if (isDeep) _lastDeepLook = DateTime.UtcNow;
        return await Task.Run(() => Look(isDeep));
    }

    public void LookDeeplyNext() => _lastDeepLook = default;

    public void SaveNotes() => usage.Save(now: true);

    /// <summary>
    /// Without something to compare with, everything would seem idle and the CPU fully loaded. It is a deep look, because that takes
    /// longest the first time, and nobody can do anything with the result before the pause is over.
    /// </summary>
    async Task LookFirstAsync()
    {
        var sinceThen = Stopwatch.StartNew();
        _scanner.Look(deep: true);
        _canSleepDeeply = CpuMeter.SleepStates() is not 1;
        _cpu = new();
        var rest = PauseForActivity - sinceThen.Elapsed;
        if (rest > TimeSpan.Zero) await Task.Delay(rest);
    }

    PcLook Look(bool deep) => new(_scanner.Look(deep), _cpu!.Read(), _canSleepDeeply);
}
