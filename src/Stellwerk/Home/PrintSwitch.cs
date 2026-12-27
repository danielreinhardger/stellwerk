using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>The switch for printing, for a PC that seldom prints.</summary>
public sealed partial class PrintSwitch(Worker worker) : TaskSwitch(worker)
{
    protected override ChangeSet PlanFor(bool on) => PrintOperation.Plan(on, WindowsServices.StartTypeOf(PrintOperation.Service));

    protected override (bool IsOn, string Text) Read()
    {
        var isOn = WindowsServices.IsRunning(PrintOperation.Service);
        return (isOn, Describe(isOn, WindowsServices.StartTypeOf(PrintOperation.Service)));
    }

    internal static string Describe(bool isOn, string? startType) =>
        startType is null ? "This Windows cannot print."
        : !isOn ? "Programs find no printer now, and no Print to PDF. Turn it on before you print."
        : StartType.IsAutomatic(startType) ? "Starts with Windows. Once you turn it off, it only runs when you turn it on here."
        : "Until you turn it off or restart Windows.";
}
