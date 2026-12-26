using Stellwerk.Common;

namespace Stellwerk.Tests.Common;

public sealed class ObservableTests : IDisposable
{
    /// <summary>A window whose thread is busy: what is posted waits.</summary>
    sealed class BusyWindow : IUiThread
    {
        public bool IsHere { get; set; }
        public Queue<Action> Waiting { get; } = [];
        public void Post(Action action) => Waiting.Enqueue(action);
    }

    readonly BusyWindow _window = new();
    readonly Entry _entry = new();
    readonly List<string?> _told = [];

    public ObservableTests()
    {
        Observable.Window = _window;
        _entry.PropertyChanged += (_, e) => _told.Add(e.PropertyName);
    }

    public void Dispose() => Observable.Window = null;

    /// <summary>The window would fail when it is told on any other thread.</summary>
    [Fact]
    public void A_change_in_the_background_is_told_on_the_thread_of_the_window()
    {
        _entry.Detail = "new";
        Assert.Empty(_told);
        _window.Waiting.Dequeue()();
        Assert.Equal([nameof(Entry.Detail)], _told);
    }

    /// <summary>A card that has been used again for another row in the meantime would show the wrong picture.</summary>
    [Fact]
    public void Whoever_stopped_listening_in_the_meantime_is_not_told()
    {
        var late = 0;
        void Listen(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => late++;
        _entry.PropertyChanged += Listen;
        _entry.Detail = "new";
        _entry.PropertyChanged -= Listen;
        _window.Waiting.Dequeue()();
        Assert.Equal((0, 1), (late, _told.Count));
    }

    [Fact]
    public void A_change_by_the_window_itself_is_told_at_once()
    {
        _window.IsHere = true;
        _entry.Detail = "new";
        Assert.Equal([nameof(Entry.Detail)], _told);
        Assert.Empty(_window.Waiting);
    }

    [Fact]
    public void The_same_value_again_is_no_change()
    {
        _entry.Detail = "";
        Assert.Empty(_window.Waiting);
    }
}
