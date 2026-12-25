using Microsoft.Win32;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Running;

/// <summary>What the installer needs from the app when it removes it. Undo records and the backups of noid-privacy stay.</summary>
public static class Removal
{
    public const string Switch = "--remove", AskSwitch = "--ask-remove";
    const string Notes = @"SOFTWARE\Stellwerk", Profiles = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    /// <summary>Removes the tasks and what the parts with administrator rights wrote. Runs with administrator rights.</summary>
    public static void Run()
    {
        AfterStart.TurnOff(userId: "");
        AutoStop.TurnOff();
        StopRequest.Unregister();
        Registry.LocalMachine.DeleteSubKeyTree(Notes, throwOnMissingSubKey: false);
        if (Directory.Exists(HandOver.UsualAnswers)) Directory.Delete(HandOver.UsualAnswers, recursive: true);
    }

    /// <summary>
    /// The records of everyone on this PC, as far as this account may read them. Windows may run the installer under another account than
    /// the one that made the changes, and removing the app takes the undo from all of them.
    /// </summary>
    public static ChangeHistory RecordsOfEveryone() => Read([DataFolder.Default, .. FoldersOfEveryone()]);

    static IEnumerable<DataFolder> FoldersOfEveryone()
    {
        using var profiles = Registry.LocalMachine.OpenSubKey(Profiles);
        foreach (var user in profiles?.GetSubKeyNames() ?? [])
        {
            using var profile = profiles!.OpenSubKey(user);
            if (profile?.GetValue("ProfileImagePath") is string home) yield return DataFolder.Of(home);
        }
    }

    public static ChangeHistory Read(IEnumerable<DataFolder> folders)
    {
        var (sets, unreadable) = (new List<ChangeSet>(), new List<string>());
        foreach (var journal in folders.Select(f => Path.GetFullPath(f.Journal)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var history = new Journal(journal).Read();
                sets.AddRange(history.Sets);
                unreadable.AddRange(history.Unreadable);
            }
            catch (UnauthorizedAccessException) { /* belongs to someone else, whose changes this account cannot know */ }
        }
        return new(sets, unreadable);
    }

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
