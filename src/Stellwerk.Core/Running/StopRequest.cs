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
    const string Stopped = "stopped", Used = "used", Failed = "failed:";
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
        var known = names.Split(',').Distinct().Take(MostNamesAtOnce)
            .Where(name => ServiceCatalog.Default.OnDemand.Any(r => r.Name == name)).ToList();
        if (known.Count == 0) return;
        var services = new OnDemandServices();
        using var answers = Registry.LocalMachine.CreateSubKey(AnswersKey);
        foreach (var name in known)
            answers.SetValue(name, FormattableString.Invariant($"{DateTime.UtcNow.Ticks}|{TryStop(services, name)}"));
    }

    /// <summary>Every user can read the answers, so they do not say whose program uses a service.</summary>
    static string TryStop(OnDemandServices services, string name)
    {
        try { return services.Stop(name) is null ? Stopped : Used; }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { return Failed + e.Message; }
    }

    /// <param name="done">
    /// Hears about each service as soon as there is an answer: null when it was stopped, otherwise the reason it still runs. Some may get
    /// no answer, because other users can keep the task busy.
    /// </param>
    public static async Task StopAsync(IReadOnlyCollection<string> services, Action<string, string?> done)
    {
        var asked = DateTime.UtcNow;
        Scheduled.Run(string.Join(',', services));
        var waiting = services.ToHashSet();
        while (waiting.Count > 0 && DateTime.UtcNow - asked < Patience)
        {
            await Task.Delay(BetweenLooks);
            using var answers = Registry.LocalMachine.OpenSubKey(AnswersKey);
            foreach (var service in services.Where(waiting.Contains))
            {
                if (Outcome(answers?.GetValue(service) as string, asked) is not { } outcome) continue;
                waiting.Remove(service);
                done(service, Explain(outcome));
            }
        }
    }

    /// <summary>The outcome in an answer, or null when it is older than the question.</summary>
    static string? Outcome(string? answer, DateTime asked) =>
        answer?.Split('|', 2) is [var ticks, var outcome]
        && long.TryParse(ticks, CultureInfo.InvariantCulture, out var at) && at >= asked.Ticks ? outcome : null;

    public static string? Explain(string outcome) =>
        outcome == Stopped ? null
        : outcome == Used ? "Something uses it right now."
        : outcome.StartsWith(Failed) ? outcome[Failed.Length..]
        : outcome;
}
