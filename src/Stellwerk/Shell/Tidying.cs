using System.Windows.Threading;

namespace Stellwerk.Shell;

/// <summary>
/// Gives memory back once a page has loaded. .NET keeps what was needed for a moment for the next time, which was more than half of what
/// Stellwerk used. A window that mostly stands there has no next time.
/// </summary>
/// <param name="allocated">How much this program has ever asked for, in bytes.</param>
/// <param name="collect">Takes about as long as drawing two pictures, and everything else waits meanwhile.</param>
/// <param name="pause">Passes the time in which nothing may happen.</param>
public sealed class Tidying(Func<long> allocated, Action collect, Func<Task> pause)
{
    /// <summary>Below that it is not worth the interruption.</summary>
    internal const long WorthIt = 8 << 20;
    static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1);

    long _tidyUntil;
    bool _isWaiting, _wasBusy;

    /// <summary>Costs nothing while nothing happens, because the window itself tells when it has finished something.</summary>
    public static void Follow(Dispatcher window)
    {
        var tidying = new Tidying(() => GC.GetTotalAllocatedBytes(),
            () => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true), () => Task.Delay(Quiet));
        window.Hooks.DispatcherInactive += (_, _) => _ = tidying.AfterWorkAsync();
    }

    /// <summary>Waits until nothing moves any more, so that nobody sees the interruption.</summary>
    public async Task AfterWorkAsync()
    {
        _wasBusy = true;
        if (_isWaiting || allocated() - _tidyUntil < WorthIt) return;
        _isWaiting = true;
        while (_wasBusy)
        {
            _wasBusy = false;
            await pause().ConfigureAwait(false);
        }
        collect();
        _tidyUntil = allocated();
        _isWaiting = false;
    }
}
