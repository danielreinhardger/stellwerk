using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class ForecastTests
{
    /// <summary>Process 1 holds 10, process 2 holds 20 and so on, so a sum tells which of them were counted.</summary>
    static readonly ProcessTable Table = new(
    [
        Process(1, 10), Process(2, 20), Process(3, 40), Process(4, 80), Process(5, 160),
    ]);

    static readonly RunningService[] Running =
    [
        new("Wia", "", 1, CanStop: true),
        new("Shared1", "", 2, CanStop: true),
        new("Shared2", "", 2, CanStop: true),
        new("CDPUserSvc_1a2b", "", 3, CanStop: true),
        new("Stuck", "", 4, CanStop: false),
    ];

    static readonly ILookup<string, int> NoApps = Apps();

    static ProcessEntry Process(int pid, long memory) => Sample.Process(pid, 0, "p.exe") with { Memory = memory };
    static ServiceRule Change(string service) => new(service, StartType.Manual, "");
    static ILookup<string, int> Apps(params (string App, int Pid)[] running) => running.ToLookup(x => x.App, x => x.Pid);
    static RunningItem IdleService(string service, int pid) => Idle(RunningItem.IdOfService(service), pid) with { Service = service };

    static RunningItem Idle(string id, int pid) =>
        new() { Id = id, Name = id, State = RunState.Idle, Processes = [Table.Find(pid)!] };

    [Fact]
    public void A_shared_process_stays_while_its_other_service_runs()
    {
        var forecast = Forecast.Of(Table, Running, [IdleService("Wia", 1), IdleService("Shared1", 2)], [], NoApps);
        Assert.Equal(new Forecast(Processes: 1, Services: 2, Memory: 10, Stop: 2, Change: 0, Remove: 0), forecast);

        forecast = Forecast.Of(Table, Running, [IdleService("Shared2", 2), IdleService("Shared1", 2)], [], NoApps);
        Assert.Equal(new Forecast(Processes: 1, Services: 2, Memory: 20, Stop: 2, Change: 0, Remove: 0), forecast);
    }

    /// <summary>"Stuck" only ends at a restart, and CDPUser is another service than CDPUserSvc.</summary>
    [Fact]
    public void Two_ways_to_stop_the_same_service_count_once()
    {
        ServiceRule[] open = [Change("wia"), Change("CDPUserSvc"), Change("CDPUser"), Change("Stuck")];
        var forecast = Forecast.Of(Table, Running, [IdleService("Wia", 1)], open, NoApps);
        Assert.Equal(new Forecast(Processes: 2, Services: 2, Memory: 50, Stop: 1, Change: 2, Remove: 0), forecast);
    }

    [Fact]
    public void An_idle_program_of_an_unwanted_app_counts_once_and_one_that_has_ended_does_not()
    {
        var forecast = Forecast.Of(Table, Running, [Idle("app:x", 5)], [], Apps(("Copilot", 5), ("Copilot", 99)));
        Assert.Equal(new Forecast(Processes: 1, Services: 0, Memory: 160, Stop: 1, Change: 0, Remove: 1), forecast);
    }

    [Fact]
    public void Nothing_to_do_means_nothing_to_gain() =>
        Assert.Equal(Forecast.None, Forecast.Of(Table, Running, [], [], NoApps, wakes: _ => 5));

    [Fact]
    public void Adds_up_the_wake_ups_of_what_ends()
    {
        var forecast = Forecast.Of(Table, Running, [IdleService("Wia", 1), Idle("app:x", 5)], [], NoApps, wakes: pid => pid);
        Assert.Equal(6, forecast.Wakes);
    }
}
