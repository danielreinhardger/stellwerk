using System.ComponentModel;
using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;

namespace Stellwerk.Lists;

/// <summary>Shown where the rows would be, when there are none to show.</summary>
public sealed record Placeholder(string Glyph, string Text)
{
    public string Glyph { get; } = Glyph;
    public string Text { get; } = Text;
}

/// <summary>
/// A page with a list: search, order, groups, selection, and changing what is selected. The rows come from its <see cref="ListSource"/>.
/// </summary>
public sealed partial class ListModel : Observable, IPage, IListSink
{
    readonly Worker _worker;
    readonly MessageBar _messages;
    readonly Dictionary<string, IReadOnlyList<Row>> _parts = [];
    Dictionary<string, string> _problems = [];      // from the last run, by title

    bool _isLoading, _isOutdated, _isVisible, _showsBar;
    string _waitingFor = "", _searchText = "", _recommendText = "", _selectionText = "";
    IReadOnlyList<GroupView> _groups;
    RowOrder _order = RowOrder.All[0];
    Notice? _notice;
    Placeholder? _placeholder;
    Placeholder? _failure;      // from the last time the list was read

    public ListModel(ListSource source, Worker worker, MessageBar messages)
    {
        (Source, _worker, _messages) = (source, worker, messages);
        _groups = [.. source.Groups.Select(g => new GroupView(g, [], isOpen: false))];
        worker.PropertyChanged += OnWorkerChanged;
    }

    /// <summary>The texts of the page.</summary>
    public ListSource Source { get; }
    /// <summary>
    /// All groups, also those without rows. They are made anew whenever their rows change: if a group kept its place and only got other
    /// rows, screen readers would lose sight of those that are still the same.
    /// </summary>
    public IReadOnlyList<GroupView> Groups { get => _groups; private set => Set(ref _groups, value); }
    public IReadOnlyList<RowOrder> Orders => RowOrder.All;

    public Notice? Notice { get => _notice; private set => Set(ref _notice, value); }
    public Placeholder? Placeholder { get => _placeholder; private set => Set(ref _placeholder, value); }
    /// <summary>What is being read right now, or "".</summary>
    public string WaitingFor { get => _waitingFor; private set => Set(ref _waitingFor, value); }

    /// <summary>The text of the button that selects what is recommended, or "" when there is nothing left to select.</summary>
    public string RecommendText { get => _recommendText; private set => Set(ref _recommendText, value); }
    public string SelectionText { get => _selectionText; private set => Set(ref _selectionText, value); }

    /// <summary>The bar at the bottom, with the button that changes what is selected.</summary>
    public bool ShowsBar
    {
        get => _showsBar;
        private set
        {
            Set(ref _showsBar, value);
            if (_isVisible) _messages.IsRaised = value;
        }
    }

    /// <summary>Only the page on screen can be in the way of the message at the bottom of the window.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            _isVisible = value;
            // Not when it goes: the page that takes its place may have said so before.
            if (value) _messages.IsRaised = ShowsBar;
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value)) FillGroups();
        }
    }

    public RowOrder Order
    {
        get => _order;
        set
        {
            if (Set(ref _order, value) && _parts.Count > 0) FillGroups();
        }
    }

    IEnumerable<Row> Rows => _parts.Values.SelectMany(part => part);
    List<Row> Selected => [.. Rows.Where(r => r.IsSelected && r.CanSelect)];
    IEnumerable<Row> Recommended => Rows.Where(r => r.IsRecommended && r.CanSelect && !r.IsSelected);

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        Placeholder = _failure = null;
        try
        {
            do
            {
                _isOutdated = false;
                await Source.LoadAsync(this);
            }
            while (_isOutdated);
            if (!Rows.Any()) Placeholder = NothingThere;
        }
        catch (Exception e) { Placeholder = _failure = new(Glyphs.Error, "This list could not be loaded. " + e.Message); }
        finally
        {
            WaitingFor = "";
            _isLoading = false;
        }
    }

    Placeholder NothingThere => new(Glyphs.Check, Source.EmptyText);

    void IListSink.ShowWaiting(string forWhat) => WaitingFor = forWhat;
    void IListSink.ShowNotice(Notice? notice) => Notice = notice;

    void IListSink.ShowRows(string part, IReadOnlyList<Row> rows)
    {
        foreach (var row in rows)
        {
            row.PropertyChanged += OnRowChanged;
            row.IsFree = _worker.IsIdle;
            row.Problem = _problems.GetValueOrDefault(row.Title) is { Length: > 0 } reason ? "Did not work last time. " + reason : "";
        }
        _parts[part] = rows;
        FillGroups();
        ShowSelection();
    }

    void FillGroups()
    {
        var text = SearchText.Trim();
        var matches = Rows.Where(r => r.Matches(text));
        var byGroup = (Source.Sorts ? Order.Sort(matches) : matches).ToLookup(r => r.Group);
        Groups = [.. Groups.Select(Filled)];
        Placeholder = byGroup.Count > 0 ? null
            : text != "" ? new(Glyphs.Search, $"Nothing matches \"{text}\".")
            : _isLoading ? null
            : _failure ?? NothingThere;

        GroupView Filled(GroupView old)
        {
            var hasHit = text != "" && byGroup.Contains(old.Group);      // which nobody would see in a closed group
            return new(old.Group, [.. byGroup[old.Group]], isOpen: old.IsOpen || hasHit);
        }
    }

    void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Row.IsSelected)) ShowSelection();
    }

    void OnWorkerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Worker.IsIdle)) return;
        foreach (var row in Rows) row.IsFree = _worker.IsIdle;
        ShowSelection();
    }

    void ShowSelection()
    {
        var selected = Selected.Count;
        SelectionText = $"{selected} selected";
        RecommendText = Recommended.Count() switch
        {
            0 => "",
            1 => "Select the recommended one",
            var several => $"Select {several} recommended",
        };
        ShowsBar = selected > 0 && _worker.IsIdle;
    }

    /// <summary>Selects a row, or takes it out of the selection.</summary>
    public void Toggle(Row row)
    {
        if (row.IsFree && row.CanSelect && row.Phase == Phase.None) row.IsSelected = !row.IsSelected;
    }

    public void SelectRecommended()
    {
        foreach (var row in Recommended.ToList()) row.IsSelected = true;
    }

    public void ClearSelection()
    {
        foreach (var row in Selected) row.IsSelected = false;
    }

    /// <summary>Asks, changes what is selected and reads the list again.</summary>
    public async Task ChangeSelectedAsync()
    {
        var rows = Selected;
        var set = Source.Plan(rows);
        // Noted before the run, because stopping early takes the rest out of the set.
        var steps = set.Items.Zip(rows, (item, row) => (row.Title, Item: item)).ToList();
        var question = new Question(set.Title + "?", Source.DialogText, Source.Verb, rows.ConvertAll(LineOf));
        if (!await _worker.ReviewAndApplyAsync(set, question, rows)) return;
        _problems = ProblemsOf(steps);
        ClearSelection();
        _isOutdated = true;     // if the list is still being read, it is read once more
        await LoadAsync();
    }

    static Entry LineOf(Row row) => new()
    {
        Title = row.Title,
        Detail = row.State == "" ? row.Meta : row.State,
        Icon = row.Icon,
        Glyph = row.Glyph,
    };

    /// <summary>What is still in the list after a run gets the reason why. One reason for all is already in the message below.</summary>
    static Dictionary<string, string> ProblemsOf(IReadOnlyList<(string Title, ChangeItem Item)> steps)
    {
        var failed = steps.Where(s => s.Item.Status == ItemStatus.Failed).ToList();
        var hasOneReason = failed.Count > 1 && failed.Count == steps.Count && failed.DistinctBy(s => s.Item.Message).Count() == 1;
        return hasOneReason ? [] : failed.DistinctBy(s => s.Title).ToDictionary(s => s.Title, s => s.Item.Message ?? "");
    }
}
