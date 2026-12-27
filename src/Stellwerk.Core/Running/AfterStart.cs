using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>What the last run after a start did.</summary>
/// <param name="Closed">Keys from <see cref="Closable"/>.</param>
public sealed record StartReport(DateTime Time, IReadOnlyList<string> Closed);

/// <summary>What the user wants closed after each start, and what came of it. Only notes, so a damaged file is as good as none.</summary>
public sealed class StartNotes(DataFolder data)
{
    /// <summary>Keys from <see cref="Closable"/>. Empty until the user has chosen something.</summary>
    public HashSet<string> Chosen
    {
        get => (Read(data.AfterStartChoice, RunningJson.Default.ListString) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        set => SafeFile.Write(data.AfterStartChoice, Json.Write(value.Order().ToList(), RunningJson.Default.ListString));
    }

    /// <summary>Null when there was no run yet.</summary>
    public StartReport? Last
    {
        get => Read(data.AfterStartReport, RunningJson.Default.StartReport);
        set => SafeFile.Write(data.AfterStartReport, Json.Write(value!, RunningJson.Default.StartReport));
    }

    static T? Read<T>(string file, JsonTypeInfo<T> type) where T : class
    {
        try { return File.Exists(file) ? Json.Read(File.ReadAllText(file), type) : null; }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }
}

/// <summary>
/// Closes what the user chose, shortly after each start of Windows. It runs without a window and with the user's normal rights, asks
/// nobody, and only closes what is not in use. What comes back after that stays, because something needs it.
/// </summary>
/// <param name="look">What runs right now.</param>
/// <param name="wait">Passes the time between two looks.</param>
public sealed class AfterStart(Func<IReadOnlyList<RunningItem>> look,
    Func<IReadOnlyCollection<RunningItem>, Task<IReadOnlyList<StopResult>>> stop, Func<Task> wait)
{
    public const string Switch = "--after-start";
    /// <summary>Some things only start minutes after the sign-in, so it looks for five minutes.</summary>
    internal const int Looks = 20;
    static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(15);

    /// <summary>Returns the keys of what it closed.</summary>
    public async Task<IReadOnlyList<string>> RunAsync(IReadOnlySet<string> chosen)
    {
        var closed = new List<string>();
        look();     // activity is the difference between two looks
        for (var n = 0; n < Looks && closed.Count < chosen.Count; n++)
        {
            await wait();
            var unused = look().Where(i => i.State == RunState.Idle && i.Key is { } key && chosen.Contains(key) && !closed.Contains(key));
            var results = await stop([.. unused]);
            closed.AddRange(results.Where(r => r.Problem is null).Select(r => r.Item.Key!));
        }
        return closed;
    }

    /// <summary>Runs inside the task.</summary>
    public static async Task RunAsync(DataFolder data)
    {
        var (notes, scanner) = (new StartNotes(data), new RunningScanner());
        var run = new AfterStart(() => scanner.Look(deep: true).Items, unused => new Stopper().StopAsync(unused),
            () => Task.Delay(BetweenLooks));
        notes.Last = new(DateTime.Now, await run.RunAsync(notes.Chosen));
    }

    /// <summary>There is one task per PC, so it can only be on for one user at a time.</summary>
    public static bool IsOnFor(string userId) => TaskOf(userId).Owner == userId;

    internal static void TurnOn(string program, string userId)
    {
        LeaveOthersAlone(userId);
        TaskOf(userId).Register(program);
    }

    internal static void TurnOff(string userId)
    {
        LeaveOthersAlone(userId);
        TaskOf(userId).Delete();
    }

    static void LeaveOthersAlone(string userId)
    {
        if (TaskOf(userId).Owner is { } owner && owner != userId)
            throw new InvalidOperationException("Another user of this PC has this on, and it only works for one at a time.");
    }

    /// <summary>For a new version: puts the task there once more as it should be, if anybody uses it.</summary>
    public static void Renew(string program)
    {
        if (TaskOf("").Owner is { } owner) TaskOf(owner).Register(program);
    }

    /// <summary>For the removal of the app, whoever uses it.</summary>
    internal static void Remove() => TaskOf("").Delete();
    internal static string TaskXml(string program, string userId) => TaskOf(userId).Xml(program);

    /// <param name="userId">Who has to sign in, and with whose rights it runs.</param>
    static ScheduledTask TaskOf(string userId) => new("Stellwerk - close after start", arguments: Switch,
        "Closes the background programs you chose, shortly after you sign in. Turn it off in Stellwerk on the Home page.",
        $"<LogonTrigger><UserId>{userId}</UserId><Delay>PT1M</Delay></LogonTrigger>", whenBusy: "IgnoreNew", minutes: 10, userId);
}
