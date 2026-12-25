using Stellwerk.Core.Changes;
using Stellwerk.Shell;

namespace Stellwerk.Tests.Support;

/// <summary>The parts that all pages share, with a journal in a temporary folder and one operation that changes nothing.</summary>
sealed class TestShell : TemporaryFolder
{
    public TestShell(string operation = FakeOperation.Id)
    {
        Operation = new(operation);
        Journal = new(Folder);
        Log = new(new SameThread());
        Worker = new(new Engine(Journal, [Operation], elevator: null), Dialog, Messages, Log, new SameThread());
    }

    public FakeOperation Operation { get; }
    public FakeDialog Dialog { get; } = new();
    public MessageBar Messages { get; } = new();
    public Journal Journal { get; }
    public ActivityLog Log { get; }
    public Worker Worker { get; }

    /// <summary>One item per target. Each is called like its target in capitals.</summary>
    public ChangeSet Plan(string title, params string[] targets) => new()
    {
        Title = title,
        Items = [.. targets.Select(t => new ChangeItem { Op = Operation.Name, Target = t, Label = t.ToUpperInvariant(), After = "new" })],
    };

    /// <summary>Puts a file into the journal that is no record.</summary>
    public string DamageJournal() => Write("damaged.json", "{ half a rec");
}
