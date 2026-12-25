using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.History;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.History;

public sealed class HistoryModelTests : IDisposable
{
    readonly TestShell _shell = new();
    readonly HistoryModel _model;

    public HistoryModelTests() => _model = new(_shell.Journal, _shell.Worker);

    public void Dispose() => _shell.Dispose();

    /// <summary>A record as it would lie in the journal, with one item per status.</summary>
    ChangeSet Save(string title, DateTime time, params ItemStatus[] items)
    {
        var changes = _shell.Plan(title, [.. items.Select((_, n) => $"{title}-{n}")]);
        changes.Time = time;
        foreach (var (item, status) in changes.Items.Zip(items)) (item.Before, item.Status) = ("old", status);
        _shell.Journal.Save(changes);
        return changes;
    }

    async Task<HistoryEntry> LoadSingleAsync()
    {
        await _model.LoadAsync();
        return Assert.Single(Assert.Single(_model.Days).Entries);
    }

    [Fact]
    public async Task Nothing_is_called_empty_before_it_was_read()
    {
        Assert.False(_model.IsEmpty);
        await _model.LoadAsync();
        Assert.True(_model.IsEmpty);
        Assert.Empty(_model.Days);
        Assert.Equal("", _model.Problem);
    }

    [Fact]
    public async Task Changes_are_grouped_by_day_with_the_newest_first()
    {
        var today = DateTime.Today;
        var older = today.AddDays(-9).AddHours(8);
        Save("Morning", today.AddMinutes(1), ItemStatus.Done);
        Save("Noon", today.AddMinutes(2), ItemStatus.Done);
        Save("Before", today.AddMinutes(-1), ItemStatus.Done);
        Save("Long ago", older, ItemStatus.Done);
        await _model.LoadAsync();
        Assert.Equal(["Today", "Yesterday", older.ToString("D")], _model.Days.Select(d => d.Title));
        Assert.Equal(["Noon", "Morning"], _model.Days[0].Entries.Select(e => e.Title));
        Assert.False(_model.IsEmpty);
    }

    [Fact]
    public async Task Damaged_records_are_named_and_the_others_still_shown()
    {
        var damaged = _shell.DamageJournal();
        Save("Good", DateTime.Now, ItemStatus.Done);
        await _model.LoadAsync();
        Assert.Equal($"Unreadable records: {damaged}", _model.Problem);
        Assert.Single(_model.Days);
    }

    [Theory]
    [InlineData("", Tone.None, true, ItemStatus.Done, ItemStatus.Done)]
    [InlineData("1 not done", Tone.Warn, true, ItemStatus.Done, ItemStatus.Failed)]
    [InlineData("1 not done", Tone.Warn, true, ItemStatus.Pending, ItemStatus.Failed)]
    [InlineData("Not done", Tone.Bad, false, ItemStatus.Failed, ItemStatus.Failed)]
    [InlineData("Interrupted", Tone.Warn, true, ItemStatus.Done, ItemStatus.Pending)]
    public async Task The_state_says_what_did_not_go_as_planned(string state, Tone tone, bool canUndo, params ItemStatus[] items)
    {
        Save("Change", DateTime.Now, items);
        var entry = await LoadSingleAsync();
        Assert.Equal((state, tone, canUndo), (entry.State, entry.Tone, entry.CanUndo));
    }

    [Fact]
    public async Task An_undone_change_says_when()
    {
        var time = DateTime.Today.AddHours(8);
        var changes = Save("Change", time, ItemStatus.Undone);
        changes.Undone = time.AddDays(1);
        _shell.Journal.Save(changes);
        var entry = await LoadSingleAsync();
        Assert.Equal(("Undone", Tone.None, false), (entry.State, entry.Tone, entry.CanUndo));
        Assert.Equal($"{time:t}  ·  1 change  ·  undone {time.AddDays(1):g}", entry.Detail);
    }

    [Fact]
    public async Task Each_line_says_what_happened_to_one_thing()
    {
        var changes = Save("c", DateTime.Now, ItemStatus.Done, ItemStatus.Done, ItemStatus.Failed, ItemStatus.Pending, ItemStatus.Undone);
        changes.Items[1].Message = "Restart Windows.";
        changes.Items[2].Message = "Access denied.";
        _shell.Journal.Save(changes);
        var entry = await LoadSingleAsync();
        Assert.Equal($"{changes.Time:t}  ·  5 changes", entry.Detail);
        Assert.Equal(
            [
                new HistoryLine("C-0"),
                new HistoryLine("C-1. Restart Windows."),
                new HistoryLine("C-2: not done. Access denied.", Tone.Bad),
                new HistoryLine("C-3: interrupted, may be half done", Tone.Warn),
                new HistoryLine("C-4: undone"),
            ],
            entry.Lines);
    }

    [Theory]
    [InlineData("Apps", Glyphs.Apps)]
    [InlineData("Updates", Glyphs.Updates)]
    [InlineData("Privacy", Glyphs.Privacy)]
    [InlineData("Windows settings", Glyphs.Settings)]
    [InlineData("Services", Glyphs.Services)]
    public async Task The_symbol_is_that_of_the_page_it_came_from(string area, string glyph)
    {
        var changes = Save("Change", DateTime.Now, ItemStatus.Done);
        changes.Area = area;
        _shell.Journal.Save(changes);
        Assert.Equal(glyph, (await LoadSingleAsync()).Glyph);
    }

    [Fact]
    public async Task A_change_waits_for_a_newer_one_to_the_same_thing()
    {
        var time = DateTime.Today.AddMinutes(1);
        Save("Same", time, ItemStatus.Done);
        var newer = Save("Same", time.AddMinutes(1), ItemStatus.Done);
        await _model.LoadAsync();
        var entries = _model.Days[0].Entries;
        Assert.True(entries[0] is { IsFree: true, BlockedBy: null });
        Assert.False(entries[1].IsFree);
        Assert.Equal($"Undo \"Same\" from {newer.Time:t} first. It changed the same thing later.", entries[1].BlockedBy);
    }

    [Fact]
    public async Task Undo_restores_the_state_and_shows_it()
    {
        await _shell.Worker.ApplyAsync(_shell.Plan("Change", "a"));
        await _model.UndoAsync(await LoadSingleAsync());
        Assert.Equal("old", _shell.Operation.State["a"]);
        Assert.Equal("Undone", Assert.Single(_model.Days[0].Entries).State);
    }

    [Fact]
    public async Task A_finished_run_shows_up_while_the_page_is_visible()
    {
        await _shell.Worker.ApplyAsync(_shell.Plan("Unseen", "a"));
        Assert.Empty(_model.Days);

        var loaded = new TaskCompletionSource();
        _model.PropertyChanged += (_, _) => loaded.TrySetResult();
        _model.IsVisible = true;
        await _shell.Worker.ApplyAsync(_shell.Plan("Seen", "b"));
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(["Seen", "Unseen"], _model.Days[0].Entries.Select(e => e.Title));
    }
}
