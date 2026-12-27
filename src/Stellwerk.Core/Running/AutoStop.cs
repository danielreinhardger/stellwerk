using System.ComponentModel;
using System.Globalization;
using Microsoft.Win32;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>
/// Optional schedule: every 5 minutes, stop on-demand services that nobody has used for 10. Whether the task is there is the only
/// on/off state there is.
/// </summary>
public static class AutoStop
{
    public const string Switch = "--stop-idle";
    const string NotesKey = @"SOFTWARE\Stellwerk\AutoStop";     // only administrators can write here
    const string LastStopValue = "Last";
    const string EveryFiveMinutes = "<TimeTrigger><Repetition><Interval>PT5M</Interval></Repetition>"
        + "<StartBoundary>2026-01-01T00:00:00</StartBoundary></TimeTrigger>";

    static readonly ScheduledTask Scheduled = new("Stellwerk - stop idle services", arguments: Switch,
        $"Stops on-demand services such as WIA after {IdleTimer.LongEnough.TotalMinutes:0} minutes without use. "
        + "Turn it off in Stellwerk on the Home page.", EveryFiveMinutes, whenBusy: "IgnoreNew");

    public static bool IsOn => Scheduled.IsEnabled;
    public static string TaskXml(string program) => Scheduled.Xml(program);

    internal static void TurnOn(string program) => Scheduled.Register(program);

    internal static void TurnOff()
    {
        Scheduled.Delete();
        Registry.LocalMachine.DeleteSubKeyTree(NotesKey, throwOnMissingSubKey: false);
    }

    /// <summary>One pass over all covered services. Runs inside the task.</summary>
    public static void Check()
    {
        using var notes = Registry.LocalMachine.CreateSubKey(NotesKey);
        var (table, running) = (ProcessTable.Read(), ServiceTable.Read());
        var alone = running.FindAll(s => !ServiceTable.SharesProcess(running, s.Name));
        foreach (var rule in ServiceCatalog.Default.OnDemand)
        {
            try { Check(rule, alone.Find(s => s.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase)), table, notes); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                /* not installed, just ended or refused: the next pass looks again */
            }
        }
    }

    static void Check(ServiceRule rule, RunningService? service, ProcessTable table, RegistryKey notes)
    {
        var isCandidate = service is { CanStop: true } && WindowsServices.StartTypeOf(rule.Name) == StartType.Manual;
        if (!isCandidate || table.Find(service!.Pid) is not { } process)
        {
            notes.DeleteValue(rule.Name, throwOnMissingValue: false);
            return;
        }
        var last = IdleTimer.Parse(notes.GetValue(rule.Name) as string);
        var (next, stop) = IdleTimer.Check(last, process.Pid, process.CpuMs, IsInUse, DateTime.UtcNow);
        if (!stop)
        {
            notes.SetValue(rule.Name, next.Write());
            return;
        }
        notes.DeleteValue(rule.Name, throwOnMissingValue: false);       // if stopping fails, the time starts again
        if (new OnDemandServices().Stop(rule.Name) is null) notes.SetValue(LastStopValue, $"{rule.Name}|{DateTime.UtcNow:O}");

        bool IsInUse() => ServiceUsers.NameOf(new(rule.Name, rule.Idle!, process.Pid)) is not null;
    }

    public static (string Service, DateTime Time)? LastStop()
    {
        using var notes = Registry.LocalMachine.OpenSubKey(NotesKey);
        if ((notes?.GetValue(LastStopValue) as string)?.Split('|') is not [var service, var text]) return null;
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
            ? (service, time.ToLocalTime())
            : null;
    }
}
