using Stellwerk.Core.Apps;
using Stellwerk.Core.Topics;
using Stellwerk.Shell;

namespace Stellwerk.Privacy;

/// <summary>Turns off what Windows does about one topic, wherever it does it.</summary>
public sealed class TopicList
{
    readonly Worker _worker;
    readonly Func<IReadOnlyList<(Topic Topic, IReadOnlyList<TopicPart> Parts)>> _read;

    public TopicList(Worker worker) : this(worker, ReadThisPc) { }

    /// <param name="read">Finds the parts of every topic.</param>
    internal TopicList(Worker worker, Func<IReadOnlyList<(Topic Topic, IReadOnlyList<TopicPart> Parts)>> read)
    {
        (_worker, _read) = (worker, read);
        worker.PropertyChanged += (_, _) =>
        {
            foreach (var card in Cards) card.IsFree = worker.IsIdle;
        };
    }

    public IReadOnlyList<TopicCard> Cards { get; } = [.. TopicCatalog.Topics.Select(topic => new TopicCard(topic))];

    public async Task RefreshAsync()
    {
        var found = await Task.Run(_read);
        foreach (var (card, (topic, parts)) in Cards.Zip(found)) card.Show(topic, parts);
    }

    public async Task TurnOffAsync(TopicCard card)
    {
        if (!card.CanTurnOff) return;
        var (set, question) = card.Plan();
        if (await _worker.ReviewAndApplyAsync(set, question)) await RefreshAsync();
    }

    static List<(Topic, IReadOnlyList<TopicPart>)> ReadThisPc()
    {
        var installed = StoreApps.Removable();
        var programs = DesktopPrograms.Read().Names;
        return [.. TopicCatalog.Topics.Select(topic => (topic, TopicReport.Read(topic, installed, programs)))];
    }
}
