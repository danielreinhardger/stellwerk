using System.ComponentModel;
using System.Globalization;
using Microsoft.Win32;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>
/// "Stop now" without an approval prompt. The installer registers a task without a schedule. Any user may start it, but it only
/// ever stops services from the list that nothing uses, and Windows starts those again on request.
/// </summary>
public static class StopRequest
{
    public const string Switch = "--stop-now", SetupSwitch = "--setup";
    const string AnswersKey = @"SOFTWARE\Stellwerk\StopNow";        // only administrators can write here
    const string Stopped = "stopped", Used = "used:", Failed = "failed:";
    const int MostNamesAtOnce = 20;
    static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(150), Patience = TimeSpan.FromSeconds(30);

    static readonly ScheduledTask Scheduled = new("Stellwerk - stop on request", arguments: $"{Switch} $(Arg0)",
        "Stops on-demand services that nothing uses, when you ask for it in Stellwerk.", trigger: "", whenBusy: "Queue");

    public static bool IsAvailable => Scheduled.IsEnabled;
    public static void Register(string program) => Scheduled.Register(program);
    internal static void Unregister() => Scheduled.Delete();
    public static string TaskXml(string program) => Scheduled.Xml(program);

    /// <summary>Runs inside the task. The names come from an unprivileged program, so each is checked against the list.</summary>
    /// <param name="names">Separated by commas.</param>
    public static void Handle(string names)
    {
        using var answers = Registry.LocalMachine.CreateSubKey(AnswersKey);
        foreach (var name in names.Split(',').Distinct().Take(MostNamesAtOnce))
        {
            if (ServiceCatalog.Default.OnDemand.All(r => r.Name != name)) continue;
            answers.SetValue(name, FormattableString.Invariant($"{DateTime.UtcNow.Ticks}|{TryStop(name)}"));
        }
    }

    static string TryStop(string service)
    {
        try { return OnDemandServices.Stop(service) is { } user ? Used + user : Stopped; }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { return Failed + e.Message; }
    }

    /// <summary>Per service null when it was stopped, otherwise the reason it still runs.</summary>
    public static async Task<Dictionary<string, string?>> StopAsync(IReadOnlyCollection<string> services)
    {
        var asked = DateTime.UtcNow;
        Scheduled.Run(string.Join(',', services));
        var done = new Dictionary<string, string?>();
        while (done.Count < services.Count && DateTime.UtcNow - asked < Patience)
        {
            await Task.Delay(BetweenLooks);
            using var answers = Registry.LocalMachine.OpenSubKey(AnswersKey);
            foreach (var service in services.Where(s => !done.ContainsKey(s)))
                if (Outcome(answers?.GetValue(service) as string, asked) is { } outcome) done[service] = Explain(outcome);
        }
        foreach (var service in services) done.TryAdd(service, "No answer from Windows. It may still be stopping.");
        return done;
    }

    /// <summary>The outcome in an answer, or null when it is older than the question.</summary>
    static string? Outcome(string? answer, DateTime asked) =>
        answer?.Split('|', 2) is [var ticks, var outcome]
        && long.TryParse(ticks, CultureInfo.InvariantCulture, out var at) && at >= asked.Ticks ? outcome : null;

    public static string? Explain(string outcome) =>
        outcome == Stopped ? null
        : outcome.StartsWith(Used) ? $"In use by {outcome[Used.Length..]}."
        : outcome.StartsWith(Failed) ? outcome[Failed.Length..]
        : outcome;
}
