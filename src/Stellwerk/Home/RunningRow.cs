using System.Diagnostics.CodeAnalysis;
using Stellwerk.Common;
using Stellwerk.Core.Running;

namespace Stellwerk.Home;

/// <summary>Something that runs in the background, as a row that follows what happens to it.</summary>
public sealed class RunningRow : Entry
{
    static readonly TimeSpan BetweenLookUps = TimeSpan.FromSeconds(10);

    string _memory = "", _note = "";
    IReadOnlyList<Fact> _usage = [];
    bool _canStop, _isStopping, _isGone;
    DateTime _lookedUp;

    public RunningRow(RunningItem item, Func<RunningItem, IReadOnlyList<Fact>> detailsOf)
    {
        Update(item);
        Title = item.Name;
        Glyph = GlyphOf(item);
        Picture = Icons.For(item.Picture);
        Details = new(() => detailsOf(Item));
    }

    public RunningItem Item { get; private set; }

    public string Memory { get => _memory; private set => Set(ref _memory, value); }
    /// <summary>What it takes from the PC, for the tooltip.</summary>
    public IReadOnlyList<Fact> Usage { get => _usage; private set => Set(ref _usage, value); }
    public bool CanStop { get => _canStop; private set => Set(ref _canStop, value); }

    /// <summary>What happened when it was stopped, or "".</summary>
    public string Note { get => _note; set => Set(ref _note, value); }
    public bool IsStopping { get => _isStopping; set => Set(ref _isStopping, value); }
    /// <summary>It was stopped, and the row is about to leave.</summary>
    public bool IsGone { get => _isGone; set => Set(ref _isGone, value); }

    [MemberNotNull(nameof(Item))]
    public void Update(RunningItem item)
    {
        Item = item;
        Detail = Describe(item);
        Memory = Format.Bytes(item.Memory);
        Usage = [new("Memory", Memory), new("Threads", Format.Number(item.Threads)), new("Handles", Format.Number(item.Handles))];
        CanStop = item.State is RunState.Idle or RunState.Unknown;
        RefreshDetails();
    }

    void RefreshDetails()
    {
        if (Details is not { IsOpen: true } || DateTime.UtcNow - _lookedUp <= BetweenLookUps) return;
        _lookedUp = DateTime.UtcNow;
        _ = Details.RefreshAsync();
    }

    static string GlyphOf(RunningItem item) =>
        item.Glyph is { } code ? Glyphs.FromCode(code)
        : item.IsService ? Glyphs.Services
        : Glyphs.Program;

    static string Describe(RunningItem item) => item.State switch
    {
        RunState.InUse or RunState.Fixed => item.Why!,
        RunState.Unknown => $"{item.What}  ·  running since {item.Since.ToString(item.Since.Date == DateTime.Today ? "t" : "g")}",
        _ => $"{item.What} {item.Back}",
    };
}
