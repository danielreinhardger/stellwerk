using Stellwerk.Core.Changes;
using Stellwerk.Lists;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Lists;

sealed class FakeList(Func<IListSink, Task> load, bool sorts = false) : ListSource
{
    public static readonly RowGroup First = new("First"), Second = new("Second"), Folded = new("Folded", Folds: true);

    public override string Title => "Things";
    public override string Intro => "Some things.";
    public override string SearchHint => "Search things";
    public override string Verb => "Change";
    public override string DialogText => "This can be undone.";
    public override string EmptyText => "No things found.";
    public override IReadOnlyList<RowGroup> Groups { get; } = [First, Second, Folded];
    public override bool Sorts => sorts;
    public override Task LoadAsync(IListSink sink) => load(sink);
    protected override string TitleOf(IReadOnlyList<Row> rows) => $"Change {rows.Count} things";
}

/// <summary>Keeps what a list delivers.</summary>
sealed class Collector : IListSink
{
    public List<Row> Rows { get; } = [];
    public void ShowRows(string part, IReadOnlyList<Row> rows) => Rows.AddRange(rows);
    public void ShowNotice(Notice? notice) { }
    public void ShowWaiting(string forWhat) { }
}

/// <summary>A list page with everything it needs, and undo records in a folder of its own.</summary>
sealed class TestPage : TemporaryFolder
{
    /// <summary>A step fails with the text in After, unless that is empty.</summary>
    public FakeOperation Operation { get; } = new();
    /// <summary>Called for each step, while it runs.</summary>
    public Action OnStep { get; set; } = () => { };
    public MessageBar Messages { get; } = new();
    public FakeDialog Dialog { get; }
    public Worker Worker { get; }
    public ListModel Model { get; }

    public TestPage(Func<IListSink, Task> load, bool sorts = false, bool agrees = true)
    {
        var ui = new SameThread();
        var engine = new Engine(new Journal(Folder), [Operation], elevator: null);
        Operation.OnStep = Run;
        Dialog = new(agrees);
        Worker = new(engine, Dialog, Messages, new ActivityLog(ui), ui);
        Model = new(new FakeList(load, sorts), Worker, Messages);
    }

    void Run(ChangeItem item)
    {
        OnStep();
        if (item.After != "") throw new InvalidOperationException(item.After);
    }

    /// <summary>A page that makes the same rows each time it is loaded.</summary>
    public static async Task<TestPage> WithAsync(Func<IReadOnlyList<Row>> rows, bool sorts = false, bool agrees = true)
    {
        var page = new TestPage(sink =>
        {
            sink.ShowRows("all", rows());
            return Task.CompletedTask;
        }, sorts, agrees);
        await page.Model.LoadAsync();
        return page;
    }

    public GroupView this[RowGroup group] => Model.Groups.Single(g => g.Group == group);
    public Row this[string title] => Model.Groups.SelectMany(g => g.Rows).Single(r => r.Title == title);
}
