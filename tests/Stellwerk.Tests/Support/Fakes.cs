using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.Tests.Support;

/// <summary>There is no window, so everything posted runs at once.</summary>
sealed class SameThread : IUiThread
{
    public bool IsHere => true;
    public void Post(Action action) => action();
}

/// <summary>Always gives the same answer and notes what was asked.</summary>
sealed class FakeDialog(bool answer = true) : IDialog
{
    public bool Answer { get; set; } = answer;
    public List<Question> Asked { get; } = [];

    public Task<bool> AskAsync(Question question)
    {
        Asked.Add(question);
        return Task.FromResult(Answer);
    }
}

sealed class FakeNavigator : INavigator
{
    public List<PageId> Visited { get; } = [];
    public Dictionary<PageId, string> Badges { get; } = [];

    public void Go(PageId page) => Visited.Add(page);
    public Task ReloadAsync() => Task.CompletedTask;
    public void SetBadge(PageId page, string text) => Badges[page] = text;
}
