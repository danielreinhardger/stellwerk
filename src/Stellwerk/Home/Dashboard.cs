using Stellwerk.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;

namespace Stellwerk.Home;

/// <summary>The PC in four numbers: now, and after everything Stellwerk recommends is done.</summary>
public sealed partial class Dashboard : Observable
{
    const double Gigabyte = 1 << 30;
    /// <summary>Per second. Fewer are not worth a sentence.</summary>
    const int ManyWakes = 10;

    string _forecast = "";

    public Tile Processes { get; } = new("Processes", Glyphs.Services, "Everything that runs, as in Task Manager");
    public Tile Services { get; } =
        new("Services", Glyphs.WindowsService, "Windows services and services of your programs that run");
    public Tile Cpu { get; } = new("CPU", Glyphs.Cpu,
        "Load and clock speed as in Task Manager. Deep sleep is the time the CPU spends in its power-saving sleep states.");
    public Tile Memory { get; } = new("Memory in use", Glyphs.Memory, "Memory that programs and Windows hold right now");

    public IReadOnlyList<Tile> Tiles => [Processes, Services, Cpu, Memory];

    /// <summary>What has to be done to get there, as a sentence.</summary>
    public string Forecast { get => _forecast; private set => Set(ref _forecast, value); }

    public void Show(PcLook look)
    {
        var (now, gain) = (look.Scan.Load, look.Scan.Forecast);
        Processes.Content = Compare(now.Processes, gain.Processes, Format.Number) with
        {
            Unit = $"{Format.Number(now.Threads)} threads\n{Format.Number(now.Handles)} handles",
        };
        Services.Content = Compare(now.Services, gain.Services, Format.Number);
        Cpu.Content = Describe(look.Cpu, look.CanSleepDeeply);
        Memory.Content = Compare(now.Memory.Used, gain.Memory, Format.Bytes) with
        {
            Unit = $"of {now.Memory.Total / Gigabyte:0} GB",
            Share = (double)now.Memory.Used / now.Memory.Total,
        };
        Forecast = Describe(gain);
    }

    static TileContent Compare(long now, long less, Func<long, string> write) => less > 0
        ? new(write(now), After: write(now - less), State: "\u2212" + write(less))
        : new(write(now), After: "No change");

    /// <summary>
    /// Stopping things hardly changes the load, but the CPU can sleep more. So this tile shows power and sleep instead of a forecast.
    /// </summary>
    static TileContent Describe(CpuState? cpu, bool canSleepDeeply)
    {
        if (cpu is null) return new(Caption: "Not available");
        var sleep = canSleepDeeply ? $"Deep sleep {cpu.DeepSleep * 100:0} %" : "No deep sleep";
        var now = new TileContent($"{cpu.Load * 100:0} %", $"at {cpu.GHz:0.0} GHz", cpu.Load, Tone: Tone.None);
        return cpu.Watts is { } watts
            ? now with { Caption = "Power right now", After = $"{watts:0} W", State = sleep, Tone = canSleepDeeply ? Tone.None : Tone.Warn }
            : now with { Caption = "Resting", After = sleep };
    }

    static string Describe(Forecast gain)
    {
        var steps = StepsTo(gain);
        if (steps.Count == 0) return "Nothing to gain right now. Everything Stellwerk recommends is already done.";
        var listed = steps.Count == 1 ? steps[0] : $"{string.Join(", ", steps[..^1])} and {steps[^1]}";
        var wakes = gain.Wakes >= ManyWakes ? $" It also spares the CPU about {gain.Wakes:0} wake-ups a second." : "";
        return $"The forecast assumes {listed}.{wakes}";
    }

    static List<string> StepsTo(Forecast gain)
    {
        var steps = new List<string>();
        if (gain.Stop == 1) steps.Add("stopping the unused thing below");
        if (gain.Stop > 1) steps.Add($"stopping the {gain.Stop} unused things below");
        if (gain.Change > 0) steps.Add($"making {Format.Count(gain.Change, "recommended change")} under Services");
        if (gain.Remove > 0) steps.Add($"removing {Format.Count(gain.Remove, "unwanted app")} under Apps");
        return steps;
    }
}
