using System.Runtime.CompilerServices;
using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <param name="ActionText">The text of a button, or "" for none.</param>
/// <param name="Results">What became of each thing it is about. Without that, its details are the log.</param>
public sealed record Message(string Title, string Text = "", Tone Tone = Tone.Good, string ActionText = "", Action? Action = null,
    IReadOnlyList<Outcome>? Results = null);

/// <summary>What is below a message.</summary>
public enum MessageDetails { None, Results, Log }

/// <summary>The message at the bottom of the window. While something runs it shows how far that is.</summary>
public sealed partial class MessageBar : Observable
{
    static readonly TimeSpan TimeToRead = TimeSpan.FromSeconds(6), TimeToAct = TimeSpan.FromSeconds(10);

    bool _isOpen, _isBusy, _isRaised, _showsProgress, _showsDetails, _prefersLog, _openedItself;
    string _title = "", _text = "", _actionText = "";
    Tone _tone;
    double _progress;
    Action? _action;
    IReadOnlyList<Outcome> _results = [];
    int _latestMessage;

    public bool IsOpen { get => _isOpen; set => Set(ref _isOpen, value); }
    /// <summary>Something runs. The message then stays and cannot be closed.</summary>
    public bool IsBusy { get => _isBusy; private set => Set(ref _isBusy, value); }
    /// <summary>A page shows its own bar at the bottom, so the message moves above it.</summary>
    public bool IsRaised { get => _isRaised; set => Set(ref _isRaised, value); }

    public string Title { get => _title; private set => Set(ref _title, value); }
    public string Text { get => _text; set => Set(ref _text, value); }
    public Tone Tone { get => _tone; private set => Set(ref _tone, value); }
    public string ActionText { get => _actionText; private set => Set(ref _actionText, value); }

    public IReadOnlyList<Outcome> Results { get => _results; private set => SetDetails(ref _results, value); }

    /// <summary>The details are open below the message. When the user opens them, they stay so from one message to the next.</summary>
    public bool ShowsDetails
    {
        get => _showsDetails;
        set
        {
            _openedItself = false;
            SetDetails(ref _showsDetails, value);
        }
    }

    /// <summary>The details are the log, although there are results.</summary>
    public bool PrefersLog { get => _prefersLog; set => SetDetails(ref _prefersLog, value); }

    /// <summary>What the last three come to.</summary>
    public MessageDetails Details => !ShowsDetails ? MessageDetails.None
        : Results.Count > 0 && !PrefersLog ? MessageDetails.Results
        : MessageDetails.Log;

    void SetDetails<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (Set(ref field, value, name)) Raise(nameof(Details));
    }

    /// <summary>A batch runs step by step, so the message shows the present step and how much is done.</summary>
    public bool ShowsProgress { get => _showsProgress; private set => Set(ref _showsProgress, value); }
    /// <summary>How much is done, 0 to 1.</summary>
    public double Progress { get => _progress; set => Set(ref _progress, value); }

    /// <summary>Shows a message for a while. Errors stay until they are closed, and so does any other while the log is open.</summary>
    public void Show(Message message)
    {
        Fill(message);
        // Nobody should have to look for what went wrong.
        if (!ShowsDetails && Results.Any(r => r.Problem != "")) (ShowsDetails, _openedItself) = (true, true);
        IsOpen = true;
        if (message.Tone != Tone.Bad) _ = CloseLaterAsync(_latestMessage, message.ActionText == "" ? TimeToRead : TimeToAct);
    }

    async Task CloseLaterAsync(int message, TimeSpan time)
    {
        await Task.Delay(time);
        if (message == _latestMessage && !IsBusy && !ShowsDetails) IsOpen = false;
    }

    /// <summary>From now on something runs.</summary>
    public void Begin(string title)
    {
        Fill(new(title, Tone: Tone.None));
        (IsBusy, IsOpen) = (true, true);
    }

    /// <summary>It has ended. Closes the bar unless a message about the result follows.</summary>
    public void End()
    {
        (IsBusy, ShowsProgress, Progress, IsOpen) = (false, false, 0, false);
    }

    /// <summary>Shows progress step by step, and offers a button for as long as it runs.</summary>
    public void FollowSteps(string text, string actionText = "", Action? action = null)
    {
        ShowsProgress = true;
        (Text, ActionText, _action) = (text, actionText, action);
    }

    public void RunAction()
    {
        var action = _action;
        (ActionText, _action) = ("", null);
        if (!IsBusy) IsOpen = false;
        action?.Invoke();
    }

    void Fill(Message message)
    {
        _latestMessage++;
        if (_openedItself) ShowsDetails = false;
        PrefersLog = false;
        (Title, Text, Tone, ActionText, _action) = (message.Title, message.Text, message.Tone, message.ActionText, message.Action);
        Results = message.Results ?? [];
    }
}
