using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Changes;

/// <summary>Runs a plan with administrator rights and writes the result back to its items.</summary>
public interface IElevator
{
    /// <exception cref="OperationCanceledException">The user did not approve.</exception>
    Task RunAsync(ChangeSet plan, Direction direction, Action<string> log);
}

/// <summary>
/// The files that the window and the elevated helper exchange. The answers sit in Program Files, because a file that is written with
/// administrator rights must not be in a folder that a normal program could turn into a link to somewhere else. Each run has a folder
/// of its own there, which other users of the PC cannot open.
/// </summary>
sealed record HandOver(string Plan, string Answers)
{
    public static readonly string UsualAnswers =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Stellwerk", "answers");

    string Name => Path.GetFileNameWithoutExtension(Plan);
    public string Folder => Path.Combine(Answers, Name);
    public string Result => Path.Combine(Folder, "result.json");
    public string Log => Path.Combine(Folder, "log.txt");

    /// <summary>
    /// The folder gets rights of its own, and its name comes from whoever starts the helper. A name such as ".." would lead to another one,
    /// and that of an earlier run to the answers of another user.
    /// </summary>
    public bool IsNew => Guid.TryParseExact(Name, "N", out _) && !Directory.Exists(Folder);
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
        if (CleanEnvironment.Intruder() is { } variable)
        {
            throw new InvalidOperationException($"Your user variable {variable} makes programs load a foreign file, with administrator "
                + "rights as well. Remove it under \"Edit environment variables for your account\" in Windows, then try again.");
        }
        Directory.CreateDirectory(plansFolder);
        var files = new HandOver(Path.Combine(plansFolder, $"{Guid.NewGuid():N}.json"), HandOver.UsualAnswers);
        var content = Encoding.UTF8.GetBytes(Json.Write(plan, ChangesJson.Default.ChangeSet));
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
        ? Json.Read(await File.ReadAllTextAsync(files.Result), ChangesJson.Default.ChangeSet)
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
        var content = File.ReadAllBytes(LocalPath.Require(plan));       // checked and run from the same bytes
        if (!Checksum.Of(content).Equals(checksum, StringComparison.OrdinalIgnoreCase)) return PlanWasChanged;

        var files = new HandOver(plan, answers ?? HandOver.UsualAnswers);
        if (!files.IsNew) throw new InvalidOperationException("The window gives every plan a name of its own.");
        ProtectedFolder.CreateFor(Account.SignedIn, files.Folder);
        ForgetOldAnswers(files.Answers);
        var set = Json.Read(Encoding.UTF8.GetString(content), ChangesJson.Default.ChangeSet);
        var steps = new StepRunner(operations);
        using var log = new LogFile(files.Log);
        foreach (var item in set.Items)
        {
            // The window does these itself. A plan that has one was made by something else, to get it run with these rights.
            if (steps.NeedsAdmin(item)) steps.Run(item, direction, log);
            else (item.Status, item.Message) = (ItemStatus.Failed, "This needs no administrator rights, so it was refused.");
            // After every step, so it survives a crash halfway through.
            File.WriteAllText(files.Result, Json.Write(set, ChangesJson.Default.ChangeSet));
        }
        return Finished;
    }

    /// <summary>
    /// The window has read them long ago, but may not delete here. Version 0.1 kept its files in the folder itself, where other users
    /// could open them. Whatever one of them holds open stays until next time, and never stops a change.
    /// </summary>
    static void ForgetOldAnswers(string folder)
    {
        var all = new DirectoryInfo(folder).GetFileSystemInfos();
        foreach (var answer in all.Where(a => DateTime.UtcNow - a.LastWriteTimeUtc > KeepAnswers))
        {
            try
            {
                if (answer is DirectoryInfo run) run.Delete(recursive: true);
                else answer.Delete();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
