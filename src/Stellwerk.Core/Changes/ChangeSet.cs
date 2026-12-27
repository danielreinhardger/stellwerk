using System.Text.Json.Serialization;

namespace Stellwerk.Core.Changes;

public enum ItemStatus { Pending, Done, Failed, Undone }

public enum Direction { Apply, Undo }

/// <summary>
/// One reversible step, as it is stored in the undo record. Before and After are states in the words of its operation.
/// Records of any age have to stay readable, so properties may be added but never renamed.
/// </summary>
public sealed class ChangeItem
{
    /// <summary>The name of the operation that knows how to do and undo this.</summary>
    public string Op { get; set; } = "";
    /// <summary>What is changed, such as the name of a service.</summary>
    public string Target { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Before { get; set; }
    public string? After { get; set; }
    public ItemStatus Status { get; set; }
    /// <summary>Why it failed, or what the user should know although it worked.</summary>
    public string? Message { get; set; }
    /// <summary>What the operation needs beyond the state itself.</summary>
    public Dictionary<string, string> Data { get; set; } = [];

    /// <summary>True when undo still has something to do here. Pending means the run was interrupted, perhaps halfway.</summary>
    [JsonIgnore] public bool IsActive => Status is ItemStatus.Done or ItemStatus.Pending;

    /// <summary>Whether the last run did with it what it was meant to.</summary>
    public bool HasWorked(Direction direction) => direction == Direction.Undo ? !IsActive : Status == ItemStatus.Done;

    /// <summary>
    /// True when the order of undoing the two matters. Without a state before (<see cref="Operation.Read"/>), nobody knows what exactly a
    /// step changed, so it goes together with every other step of its kind.
    /// </summary>
    public bool Overlaps(ChangeItem other) =>
        Op == other.Op && (Before is null || other.Before is null || Touches(other.Op, other.Target));

    public bool Touches(string operation, string target) =>
        Op == operation && Target.Equals(target, StringComparison.OrdinalIgnoreCase);
}

/// <summary>What the user agreed to in one go, and what is undone in one go.</summary>
public sealed class ChangeSet
{
    public string Id { get; set; } = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
    public DateTime Time { get; set; } = DateTime.Now;
    /// <summary>The page it came from.</summary>
    public string Area { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime? Undone { get; set; }
    /// <summary>False for jobs that change nothing, such as a noid-privacy preview.</summary>
    public bool Journaled { get; set; } = true;
    public List<ChangeItem> Items { get; set; } = [];

    [JsonIgnore] public bool CanUndo => Undone is null && Items.Exists(i => i.IsActive);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ChangeSet))]
sealed partial class ChangesJson : JsonSerializerContext;
