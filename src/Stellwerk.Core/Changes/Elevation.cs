using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Changes;

/// <summary>Runs a plan with administrator rights and writes the result back to its items.</summary>
public interface IElevator
{
    /// <exception cref="OperationCanceledException">The user did not approve.</exception>
    Task RunAsync(ChangeSet plan, Direction direction, Action<string> log);
}

/// <summary>
/// The files that the window and the elevated helper exchange. The answers sit in Program Files, because a file that is written with
/// administrator rights must not be in a folder that a normal program could turn into a link to somewhere else.
/// </summary>
sealed record HandOver(string Plan, string Answers)
{
    public static readonly string UsualAnswers =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Stellwerk", "answers");

    public string Result => Path.Combine(Answers, Path.GetFileName(Plan) + ".result");
    public string Log => Path.Combine(Answers, Path.GetFileName(Plan) + ".log");
}

/// <summary>
/// Hands a plan to an elevated copy of this program: one approval per batch. The plan's checksum travels on the command line,
/// so the file cannot be swapped between approval and execution.
/// </summary>
public sealed class UacElevator(string plansFolder) : IElevator
{
    const int DeclinedByUser = 1223;
    static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(200);

    public async Task RunAsync(ChangeSet plan, Direction direction, Action<string> log)
    {
        Directory.CreateDirectory(plansFolder);
        var files = new HandOver(Path.Combine(plansFolder, $"{Guid.NewGuid():N}.json"), HandOver.UsualAnswers);
        var content = Encoding.UTF8.GetBytes(Json.Write(plan));
        await File.WriteAllBytesAsync(files.Plan, content);
        try
        {
            log("Waiting for administrator approval…");
            // The checksum of what was written and not of the file, which could be another one by now.
            using var helper = Start(ElevatedHelper.Arguments(direction, files.Plan, Checksum.Of(content)));
            await FollowAsync(helper, new(files.Log), log);
            if (helper.ExitCode == ElevatedHelper.PlanWasChanged)
                throw new InvalidOperationException("Another program changed the plan before it could run, so nothing was done.");
            TakeOver(plan, await ResultAsync(files));
        }
        finally { File.Delete(files.Plan); }
    }

    static Process Start(string[] arguments)
    {
        var helper = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var argument in arguments) helper.ArgumentList.Add(argument);
        try { return Process.Start(helper) ?? throw new InvalidOperationException("The elevated helper did not start."); }
        catch (Win32Exception e) when (e.NativeErrorCode == DeclinedByUser) { throw new OperationCanceledException("UAC cancelled"); }
    }

    static async Task FollowAsync(Process helper, LogTail tail, Action<string> log)
    {
        while (!helper.HasExited)
        {
            tail.Pump(log);
            await Task.Delay(BetweenLooks);
        }
        tail.Pump(log);
    }

    static async Task<ChangeSet> ResultAsync(HandOver files) => File.Exists(files.Result)
        ? Json.Read<ChangeSet>(await File.ReadAllTextAsync(files.Result))
        : throw new InvalidOperationException("The elevated helper ended without a result. Check the current state before you continue.");

    static void TakeOver(ChangeSet plan, ChangeSet result)
    {
        foreach (var (mine, theirs) in plan.Items.Zip(result.Items))
            (mine.Status, mine.Message, mine.Data) = (theirs.Status, theirs.Message, theirs.Data);
    }
}

/// <summary>The other side of the hand-over: what the elevated copy of this program does.</summary>
public static class ElevatedHelper
{
    public const string Switch = "--elevated";
    internal const int Finished = 0, PlanWasChanged = 3;
    static readonly TimeSpan KeepAnswers = TimeSpan.FromDays(1);

    public static string[] Arguments(Direction direction, string plan, string checksum) => [Switch, direction.ToString(), plan, checksum];

    /// <param name="answers">Where to write the log and the result. Null = the usual place.</param>
    public static int Run(Direction direction, string plan, string checksum, IEnumerable<Operation> operations, string? answers = null)
    {
        var content = File.ReadAllBytes(plan);      // checked and run from the same bytes
        if (!Checksum.Of(content).Equals(checksum, StringComparison.OrdinalIgnoreCase)) return PlanWasChanged;

        var files = new HandOver(plan, answers ?? HandOver.UsualAnswers);
        Directory.CreateDirectory(files.Answers);
        ForgetOldAnswers(files.Answers);
        var set = Json.Read<ChangeSet>(Encoding.UTF8.GetString(content));
        var steps = new StepRunner(operations);
        using var log = new LogFile(files.Log);
        foreach (var item in set.Items)
        {
            // The window does these itself. A plan that has one was made by something else, to get it run with these rights.
            if (steps.NeedsAdmin(item)) steps.Run(item, direction, log);
            else (item.Status, item.Message) = (ItemStatus.Failed, "This needs no administrator rights, so it was refused.");
            File.WriteAllText(files.Result, Json.Write(set));       // after every step, so it survives a crash halfway through
        }
        return Finished;
    }

    /// <summary>The window has read them long ago, but may not delete here.</summary>
    static void ForgetOldAnswers(string folder)
    {
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles().Where(f => DateTime.UtcNow - f.LastWriteTimeUtc > KeepAnswers))
            file.Delete();
    }
}
