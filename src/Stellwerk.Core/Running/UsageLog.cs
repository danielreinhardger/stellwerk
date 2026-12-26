using System.Text.Json;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Running;

/// <summary>One time something was used.</summary>
/// <param name="By">The program that used it, "" when it worked without one.</param>
/// <param name="Path">Where that program is.</param>
public sealed record Use(string By, string? Path, DateTime First, DateTime Last);

/// <summary>
/// Remembers who used the services and background programs on Stellwerk's lists, and when. Windows keeps no such record.
/// It only knows what it saw while Stellwerk was open, stays on this PC, and never notes which other programs someone opens.
/// </summary>
public sealed class UsageLog(string file)
{
    const int KeepPerEntry = 8;
    static readonly TimeSpan SameUse = TimeSpan.FromMinutes(3), BetweenSaves = TimeSpan.FromMinutes(1);

    internal sealed class Notes
    {
        public DateTime Since { get; set; } = DateTime.Now;
        public Dictionary<string, List<Use>> Uses { get; set; } = [];
    }

    readonly Lock _lock = new();
    readonly Lazy<Notes> _notes = new(() => Load(file));
    DateTime _saved;
    bool _changed;

    /// <summary>Since when Stellwerk takes notes.</summary>
    public DateTime Since
    {
        get
        {
            lock (_lock) return _notes.Value.Since;
        }
    }

    /// <summary>Newest first.</summary>
    public List<Use> Of(string id)
    {
        lock (_lock) return [.. (_notes.Value.Uses.GetValueOrDefault(id) ?? []).OrderByDescending(u => u.Last)];
    }

    /// <summary>Notes that something is in use. Looks shortly after each other count as one use.</summary>
    public void Seen(string id, string by, string? path, DateTime now)
    {
        lock (_lock)
        {
            if (!_notes.Value.Uses.TryGetValue(id, out var uses)) _notes.Value.Uses[id] = uses = [];
            var current = uses.FindLastIndex(u => u.By == by && now - u.Last < SameUse);
            if (current >= 0) uses[current] = uses[current] with { Last = now };
            else uses.Add(new(by, path, now, now));
            if (uses.Count > KeepPerEntry) uses.Remove(uses.MinBy(u => u.Last)!);
            _changed = true;
        }
    }

    /// <summary>Writes at most once a minute, unless told otherwise.</summary>
    public void Save(bool now = false)
    {
        lock (_lock)
        {
            if (!_changed || !now && DateTime.UtcNow - _saved < BetweenSaves) return;
            (_changed, _saved) = (false, DateTime.UtcNow);
            try { SafeFile.Write(file, Json.Write(_notes.Value, RunningJson.Default.Notes)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* only notes */ }
        }
    }

    static Notes Load(string file)
    {
        try { return File.Exists(file) ? Json.Read(File.ReadAllText(file), RunningJson.Default.Notes) : new(); }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return new();       // only notes, so starting over is fine
        }
    }
}
