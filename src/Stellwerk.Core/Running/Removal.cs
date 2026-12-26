using Microsoft.Win32;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Running;

/// <summary>What the installer needs from the app when it removes it. Undo records and the backups of noid-privacy stay.</summary>
public static class Removal
{
    public const string Switch = "--remove", AskSwitch = "--ask-remove";
    /// <summary>Hundreds of times what anyone has. Other users could fill theirs until the memory of this PC runs out.</summary>
    const long MostPerUser = 8 << 20;
    const string Notes = @"SOFTWARE\Stellwerk", Profiles = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    /// <summary>Removes the tasks and what the parts with administrator rights wrote. Runs with administrator rights.</summary>
    public static void Run()
    {
        AfterStart.Remove();
        AutoStop.TurnOff();
        StopRequest.Unregister();
        Registry.LocalMachine.DeleteSubKeyTree(Notes, throwOnMissingSubKey: false);
        if (Directory.Exists(HandOver.UsualAnswers)) Directory.Delete(HandOver.UsualAnswers, recursive: true);
    }

    /// <summary>
    /// The records of everyone on this PC, as far as this account may read them. Windows may run the installer under another account than
    /// the one that made the changes, and removing the app takes the undo from all of them.
    /// </summary>
    public static ChangeHistory RecordsOfEveryone() => Read([DataFolder.Default, .. FoldersIn(HomesOfEveryone())]);

    static List<string> HomesOfEveryone()
    {
        using var profiles = Registry.LocalMachine.OpenSubKey(Profiles);
        var homes = new List<string>();
        foreach (var user in profiles?.GetSubKeyNames() ?? [])
        {
            using var profile = profiles!.OpenSubKey(user);
            if (profile?.GetValue("ProfileImagePath") is string home) homes.Add(home);
        }
        return homes;
    }

    internal static List<DataFolder> FoldersIn(IEnumerable<string> homes) =>
        [.. homes.Select(home => (Home: home, Data: DataFolder.Of(home))).Where(f => MayLook(f.Home, f.Data)).Select(f => f.Data)];

    static bool MayLook(string home, DataFolder data)
    {
        // Someone else's folder could be a link to another PC, and looking there would sign in as whoever removes this.
        try { return !LocalPath.HasLinkBelow(home, data.Journal); }
        catch (UnauthorizedAccessException) { return false; }      // belongs to someone else, whose changes this account cannot know
    }

    /// <summary>
    /// Each record once, from the first folder that has it. Two paths can lead to the same folder without saying so: with Administrator
    /// protection, Windows shows its own account the folder of the user.
    /// </summary>
    public static ChangeHistory Read(IEnumerable<DataFolder> folders)
    {
        var (sets, unreadable) = (new List<ChangeSet>(), new List<string>());
        foreach (var journal in folders.Select(f => Path.GetFullPath(f.Journal)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (SizeOf(journal) > MostPerUser)
                {
                    unreadable.Add(journal);
                    continue;
                }
                var history = new Journal(journal).Read();
                sets.AddRange(history.Sets);
                unreadable.AddRange(history.Unreadable);
            }
            catch (UnauthorizedAccessException) { /* belongs to someone else, whose changes this account cannot know */ }
        }
        return new([.. sets.DistinctBy(set => set.Id)], [.. unreadable.DistinctBy(Path.GetFileName)]);
    }

    static long SizeOf(string folder) =>
        Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles().Sum(file => file.Length) : 0;

    /// <summary>What to ask when the records could not be looked at. An error must not count as an answer.</summary>
    public const string QuestionWhenUnknown = "Stellwerk could not find out whether changes are still in force, and only Stellwerk can "
        + "undo them. Open Stellwerk and look under History.\n\nRemove Stellwerk anyway?";

    /// <summary>
    /// What to ask before the app goes away, or null when nothing is left to undo. A damaged record counts, because nobody knows.
    /// </summary>
    public static string? Question(ChangeHistory history)
    {
        var inForce = history.Sets.Count(s => s.CanUndo) + history.Unreadable.Count;
        if (inForce == 0) return null;
        var (changes, them) = inForce == 1 ? ("1 change is", "it") : ($"{inForce} changes are", "them");
        return $"{changes} still in force, and only Stellwerk can undo {them}. Open Stellwerk and look under History.\n\n"
            + "If you remove it now, the changes stay as they are. The undo records stay too, "
            + "so you can install Stellwerk again later and undo them then.\n\n"
            + "Remove Stellwerk anyway?";
    }
}
