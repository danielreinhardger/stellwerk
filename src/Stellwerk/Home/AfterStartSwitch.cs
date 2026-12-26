using System.Collections.ObjectModel;
using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Something that can be closed after each start, with its check box.</summary>
/// <param name="key">Its key in <see cref="Closable"/>.</param>
/// <param name="changed">Called when the user changes the choice.</param>
public sealed partial class StartChoice(string key, string name, bool isChosen, Action changed) : Observable
{
    bool _isChosen = isChosen;

    public string Key => key;
    public string Name => name;
    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (Set(ref _isChosen, value)) changed();
        }
    }
}

/// <summary>The switch for closing things after each start, and the choice of what to close. The choice needs no approval.</summary>
public sealed partial class AfterStartSwitch(Worker worker, StartNotes notes) : TaskSwitch(worker)
{
    string _choicesTitle = "";

    /// <summary>What is chosen, and what else was running since the window opened. Nothing leaves this list while it is open.</summary>
    public ObservableCollection<StartChoice> Choices { get; } = [];
    public string ChoicesTitle { get => _choicesTitle; private set => Set(ref _choicesTitle, value); }
    /// <summary>What someone has opened stays open when they come back to the page.</summary>
    public bool ShowsChoices { get; set; }

    /// <summary>Adds what is not in the list yet.</summary>
    public void Offer(IEnumerable<RunningItem> running)
    {
        if (Choices.Count == 0) Add(notes.Chosen.Order(), isChosen: true);
        Add(running.Select(i => i.Key).OfType<string>(), isChosen: false);
        ChoicesTitle = $"What to close ({Choices.Count(c => c.IsChosen)})";
    }

    void Add(IEnumerable<string> keys, bool isChosen)
    {
        foreach (var key in keys.Where(key => !Choices.Any(c => c.Key.Equals(key, StringComparison.OrdinalIgnoreCase))).ToList())
            if (Closable.NameOf(key) is { } name) Choices.Add(new(key, name, isChosen, Save));
    }

    void Save()
    {
        notes.Chosen = [.. Choices.Where(c => c.IsChosen).Select(c => c.Key)];
        Offer([]);
    }

    protected override ChangeSet PlanFor(bool on) => new()
    {
        Area = "Services",
        Title = on ? "Close programs after each start" : "Stop closing programs after each start",
        Items = [AfterStartOperation.Plan(on)],
    };

    protected override (bool IsOn, string Text) Read()
    {
        var isOn = AfterStart.IsOnFor(Account.Me);
        return (isOn, Describe(isOn, notes.Chosen.Count > 0, notes.Last));
    }

    internal static string Describe(bool isOn, bool hasChoice, StartReport? last)
    {
        const string always = "Shortly after you sign in, unless something uses them.";
        if (!isOn) return always + " You choose below what to close.";
        if (!hasChoice) return always + " Nothing is chosen yet, so choose below what to close.";
        if (last is null) return always + " There was no start since you turned it on.";
        var names = last.Closed.Select(Closable.NameOf).OfType<string>().ToList();
        var closed = names.Count == 0 ? "nothing had to be closed" : "closed " + string.Join(", ", names);
        return $"{always} Last: {Format.When(last.Time)}, {closed}.";
    }
}
