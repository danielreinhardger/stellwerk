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
    bool _canSleepDeeply = true;
    DateTime _lastDeepLook;

    public async Task<PcLook> LookAsync()
    {
        if (_cpu is null) await PrepareAsync();
        var isDeep = DateTime.UtcNow - _lastDeepLook > BetweenDeepLooks;
        if (isDeep) _lastDeepLook = DateTime.UtcNow;
        return await Task.Run(() => Look(isDeep));
    }

    public void LookDeeplyNext() => _lastDeepLook = default;

    public void SaveNotes() => usage.Save(now: true);

    /// <summary>Without a first look to compare with, everything would seem idle and the CPU fully loaded.</summary>
    async Task PrepareAsync()
    {
        await Task.Run(() =>
        {
            _scanner.Look(deep: false);
            _canSleepDeeply = CpuMeter.SleepStates() is not 1;
            _cpu = new();
        });
        await Task.Delay(PauseForActivity);
    }

    PcLook Look(bool deep) => new(_scanner.Look(deep), _cpu!.Read(), _canSleepDeeply);
}
