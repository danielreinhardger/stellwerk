using Stellwerk.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Home;

namespace Stellwerk.Tests.Home;

public class DashboardTests
{
    static readonly PcLook Plain = Sample.Look();

    static Dashboard Show(PcLook look)
    {
        var dashboard = new Dashboard();
        dashboard.Show(look);
        return dashboard;
    }

    static Dashboard Show(Forecast gain) => Show(Plain with { Scan = Plain.Scan with { Forecast = gain } });
    static TileContent ShowCpu(CpuState? cpu, bool canSleepDeeply = true) =>
        Show(Plain with { Cpu = cpu, CanSleepDeeply = canSleepDeeply }).Cpu.Content;

    [Fact]
    public void Tiles_have_a_fixed_order() =>
        Assert.Equal(["Processes", "Services", "CPU", "Memory in use"], new Dashboard().Tiles.Select(t => t.Label));

    [Fact]
    public void Before_the_first_look_there_are_no_numbers() =>
        Assert.All(new Dashboard().Tiles, t => Assert.Equal(("–", "–", false), (t.Content.Value, t.Content.After, t.Content.HasShare)));

    [Fact]
    public void A_tile_shows_now_and_after_and_the_difference()
    {
        var tile = Show(Forecast.None with { Processes = 12 }).Processes.Content;
        Assert.Equal(("300", "288", "\u221212"), (tile.Value, tile.After, tile.State));
    }

    [Fact]
    public void Processes_come_with_their_threads_and_handles() =>
        Assert.Equal($"{4000:N0} threads\n{150_000:N0} handles", Show(Forecast.None).Processes.Content.Unit);

    [Fact]
    public void Nothing_to_gain_leaves_the_label_away()
    {
        var tile = Show(Forecast.None).Services.Content;
        Assert.Equal(new TileContent("90", After: "No change"), tile);
    }

    [Fact]
    public void Memory_also_shows_how_much_there_is()
    {
        var tile = Show(Forecast.None with { Memory = Sample.Gigabyte }).Memory.Content;
        Assert.Equal((Format.Bytes(8 * Sample.Gigabyte), "of 32 GB", 0.25), (tile.Value, tile.Unit, tile.Share));
        Assert.Equal((Format.Bytes(7 * Sample.Gigabyte), "\u2212" + Format.Bytes(Sample.Gigabyte)), (tile.After, tile.State));
    }

    [Fact]
    public void The_cpu_shows_power_and_sleep_instead_of_a_forecast() =>
        Assert.Equal(new TileContent("25 %", $"at {4.0:0.0} GHz", 0.25, "Power right now", "60 W", "Deep sleep 50 %", Tone.None),
            ShowCpu(Plain.Cpu));

    [Fact]
    public void A_cpu_without_deep_sleep_is_a_warning()
    {
        var tile = ShowCpu(Plain.Cpu, canSleepDeeply: false);
        Assert.Equal(("No deep sleep", Tone.Warn), (tile.State, tile.Tone));
    }

    [Theory]
    [InlineData(true, "Deep sleep 50 %")]
    [InlineData(false, "No deep sleep")]
    public void Without_a_power_meter_sleep_takes_its_place(bool canSleepDeeply, string sleep)
    {
        var tile = ShowCpu(Plain.Cpu! with { Watts = null }, canSleepDeeply);
        Assert.Equal(("Resting", sleep, ""), (tile.Caption, tile.After, tile.State));
    }

    [Fact]
    public void A_cpu_without_values_says_so() => Assert.Equal(new TileContent(Caption: "Not available"), ShowCpu(null));

    [Theory]
    [InlineData(0, 0, 0, "Nothing to gain right now. Everything Stellwerk recommends is already done.")]
    [InlineData(1, 0, 0, "The forecast assumes stopping the unused thing below.")]
    [InlineData(2, 1, 0, "The forecast assumes stopping the 2 unused things below and making 1 recommended change under Services.")]
    [InlineData(0, 3, 1, "The forecast assumes making 3 recommended changes under Services and removing 1 unwanted app under Apps.")]
    [InlineData(2, 2, 2, "The forecast assumes stopping the 2 unused things below, making 2 recommended changes under Services "
        + "and removing 2 unwanted apps under Apps.")]
    public void The_sentence_names_every_step(int stop, int change, int remove, string sentence) =>
        Assert.Equal(sentence, Show(Forecast.None with { Stop = stop, Change = change, Remove = remove }).Forecast);

    [Theory]
    [InlineData(9.9, "The forecast assumes stopping the unused thing below.")]
    [InlineData(24.4, "The forecast assumes stopping the unused thing below. It also spares the CPU about 24 wake-ups a second.")]
    public void Only_many_wake_ups_are_worth_a_sentence(double wakes, string sentence) =>
        Assert.Equal(sentence, Show(Forecast.None with { Stop = 1, Wakes = wakes }).Forecast);
}
