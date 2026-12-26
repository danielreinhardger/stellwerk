using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <param name="button">The text of the button that agrees.</param>
/// <param name="lines">What it is about, one line each.</param>
/// <param name="isInfo">Only something to read, so there is nothing to cancel.</param>
public sealed class Question(string title, string text, string button, IReadOnlyList<Entry> lines, bool isInfo = false)
{
    public string Title => title;
    public string Text => text;
    public string Button => button;
    public IReadOnlyList<Entry> Lines => lines;
    public bool IsInfo => isInfo;
}

public interface IDialog
{
    /// <summary>True when the user agreed.</summary>
    Task<bool> AskAsync(Question question);
}

/// <summary>The question in front of the window. There is only ever one, so a new one answers the old one with no.</summary>
public sealed partial class Dialog : Observable, IDialog
{
    Question? _question;
    TaskCompletionSource<bool>? _answer;

    /// <summary>Null while no question is open.</summary>
    public Question? Question { get => _question; private set => Set(ref _question, value); }

    public Task<bool> AskAsync(Question question)
    {
        _answer?.TrySetResult(false);
        _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);      // the next question may only come when this one is gone
        Question = question;
        return _answer.Task;
    }

    public void Answer(bool yes)
    {
        Question = null;
        _answer?.TrySetResult(yes);
    }
}
