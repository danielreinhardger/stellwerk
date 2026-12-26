using Microsoft.UI.Dispatching;

namespace Stellwerk.Common;

/// <summary>
/// The thread that draws the window. Whatever waits for something goes on through here. Windows would end the program without a word when
/// that fails, so it is caught and told.
/// </summary>
public sealed class WindowThread(DispatcherQueue queue) : SynchronizationContext, IUiThread
{
    /// <summary>Something that was posted did not work.</summary>
    public event Action<Exception>? Failed;

    public bool IsHere => queue.HasThreadAccess;

    public void Post(Action action) => Post(_ => action(), null);

    public override void Post(SendOrPostCallback work, object? state) => queue.TryEnqueue(() =>
    {
        try { work(state); }
        catch (Exception e) when (Failed is not null) { Failed(e); }
    });

    public override SynchronizationContext CreateCopy() => this;
}
