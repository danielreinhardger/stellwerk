using Stellwerk.Core.Changes;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>The switch for automatic stopping of unused services.</summary>
public sealed partial class AutoStopSwitch(Worker worker) : TaskSwitch(worker)
{
    protected override ChangeSet PlanFor(bool on) => Plan(on);

    protected override (bool IsOn, string Text) Read()
    {
        var isOn = AutoStop.IsOn;
        return (isOn, Describe(isOn, AutoStop.LastStop()));
    }

    internal static ChangeSet Plan(bool on) => new()
    {
        Area = "Services",
        Title = on ? "Stop unused services automatically" : "Turn off automatic stopping",
        Items = [AutoStopOperation.Plan(on)],
    };

    internal static string Describe(bool isOn, (string Service, DateTime Time)? lastStop)
    {
        if (!isOn) return "After 10 minutes without use. Programs on the list above stay up to you.";
        var last = lastStop is var (service, time)
            ? $"Last: {ServiceReport.Find(service)?.Display ?? service}, {time:t}."
            : "Nothing had to be stopped yet.";
        return "Checks every 5 minutes and stops a service after 10 minutes without use. " + last;
    }
}
