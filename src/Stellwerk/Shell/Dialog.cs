using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <param name="Button">The text of the button that agrees.</param>
/// <param name="Lines">What it is about, one line each.</param>
/// <param name="IsInfo">Only something to read, so there is nothing to cancel.</param>
public sealed record Question(string Title, string Text, string Button, IReadOnlyList<Entry> Lines, bool IsInfo = false);

public interface IDialog
{
    /// <summary>True when the user agreed.</summary>
    Task<bool> AskAsync(Question question);
}

/// <summary>The question in front of the window. There is only ever one, so a new one answers the old one with no.</summary>
public sealed class Dialog : Observable, IDialog
{
    Question? _question;
    TaskCompletionSource<bool>? _answer;

    /// <summary>Null while no question is open.</summary>
    public Question? Question { get => _question; private set => Set(ref _question, value); }

    public Task<bool> AskAsync(Question question)
    {
        _answer?.TrySetResult(false);
        _answer = new();
        Question = question;
        return _answer.Task;
    }

    public void Answer(bool yes)
    {
        Question = null;
        _answer?.TrySetResult(yes);
    }
}
