using System.ComponentModel;
using System.IO;

namespace Stellwerk.Common;

/// <summary>One line of the details below an entry.</summary>
/// <param name="Label">"" gives the text the whole line.</param>
public sealed record Fact(string Label, string Text, Tone Tone = Tone.None)
{
    // Without "init", because the compiler for pages wants to be able to set whatever is public.
    public string Label { get; } = Label;
    public string Text { get; } = Text;
    public Tone Tone { get; } = Tone;
}

/// <summary>
/// The part of an entry that folds open. What it says is only looked up then, and in the background, because that can take a moment.
/// </summary>
public sealed partial class DetailsPane(Func<IReadOnlyList<Fact>> lookUp) : Observable
{
    bool _isOpen;
    IReadOnlyList<Fact>? _facts;
    int _latestQuestion;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (Set(ref _isOpen, value) && value) _ = RefreshAsync();
        }
    }

    /// <summary>Null until the first answer is there.</summary>
    public IReadOnlyList<Fact>? Facts { get => _facts; private set => Set(ref _facts, value); }

    public async Task RefreshAsync()
    {
        var question = ++_latestQuestion;
        var answer = await Task.Run(TryLookUp);
        var isNew = question == _latestQuestion && (Facts is null || !answer.SequenceEqual(Facts));
        if (isNew) Facts = answer;      // otherwise text that someone is just marking would be drawn again
    }

    IReadOnlyList<Fact> TryLookUp()
    {
        try { return lookUp(); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or IOException or TimeoutException
            or UnauthorizedAccessException)
        {
            return [new("Not available", e.Message)];
        }
    }
}
