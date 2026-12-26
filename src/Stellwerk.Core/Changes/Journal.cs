using System.Text.Json;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Changes;

/// <summary>Stores change sets, one file each, so that they can be undone.</summary>
public sealed class Journal(string folder)
{
    /// <summary>Many times what a record needs. Other programs can put anything here, and reading it must not use up the memory.</summary>
    const long LargestRecord = 4 << 20;

    public void Save(ChangeSet set)
    {
        if (set.Journaled) SafeFile.Write(FileOf(set), Json.Write(set, ChangesJson.Default.ChangeSet));
    }

    /// <summary>Drops the record of a run that changed nothing.</summary>
    public void Forget(ChangeSet set)
    {
        if (File.Exists(FileOf(set))) File.Delete(FileOf(set));
    }

    public ChangeHistory Read()
    {
        if (!Directory.Exists(folder)) return new([], []);
        var (sets, unreadable) = (new List<ChangeSet>(), new List<string>());
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try { sets.Add(Read(file)); }
            catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                unreadable.Add(file);
            }
        }
        return new([.. sets.OrderByDescending(s => s.Time)], unreadable);
    }

    /// <summary>The file name decides about the id, because the id decides where a record is saved again.</summary>
    static ChangeSet Read(string file)
    {
        if (LocalPath.IsLink(file) || new FileInfo(file).Length > LargestRecord) throw new InvalidDataException("Not one of our records");
        var set = Json.Read(File.ReadAllText(file), ChangesJson.Default.ChangeSet);
        if (set.Items is null || set.Items.Exists(i => i?.Data is null)) throw new InvalidDataException("Incomplete record");
        set.Id = Path.GetFileNameWithoutExtension(file);
        return set;
    }

    string FileOf(ChangeSet set) => Path.Combine(folder, set.Id + ".json");
}
