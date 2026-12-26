using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace Stellwerk.Shell;

/// <summary>
/// Gives memory back once a page has loaded, and what a page took once someone has left it. .NET keeps what was needed for a moment for
/// the next time, which was 13 MB on Home. A window that mostly stands there has no next time.
/// </summary>
/// <param name="allocated">How much this program has ever asked for, in bytes.</param>
/// <param name="collect">Takes about as long as drawing one picture, and everything else waits meanwhile.</param>
/// <param name="pause">Passes the time in which nothing may happen.</param>
public sealed partial class Tidying(Func<long> allocated, Action collect, Func<Task> pause)
{
    /// <summary>Below that it is not worth the interruption.</summary>
    internal const long WorthIt = 8 << 20;
    static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1);

    long _tidyUntil;
    bool _isWaiting, _wasBusy, _isPageLeft;

    /// <summary>Costs nothing while nothing happens, because the window itself tells when it has finished something.</summary>
    public static Tidying Follow(FrameworkElement window)
    {
        var tidying = new Tidying(() => GC.GetTotalAllocatedBytes(), Collect, () => Task.Delay(Quiet));
        window.LayoutUpdated += (_, _) => _ = tidying.AfterWorkAsync();
        return tidying;
    }

    /// <summary>The controls of a page are memory of Windows, and .NET does not see how much that is.</summary>
    public void PageLeft() => _isPageLeft = true;

    /// <summary>The first round lets go of the controls, and only the second finds what they had held.</summary>
    public async Task AfterWorkAsync()
    {
        _wasBusy = true;
        if (_isWaiting || !_isPageLeft && allocated() - _tidyUntil < WorthIt) return;
        _isWaiting = true;
        do
        {
            var isUrgent = _isPageLeft;
            _isPageLeft = false;
            for (var round = 0; round < 2; round++)
            {
                await (isUrgent ? pause() : QuietAsync());
                collect();
            }
        }
        while (_isPageLeft);        // meanwhile, someone went on to the next page
        _tidyUntil = allocated();
        _isWaiting = false;
    }

    /// <summary>
    /// Waits until nothing moves any more, so that nobody sees the interruption. After a page this would take too long: the next one
    /// may be there by then, and Windows keeps the memory of both.
    /// </summary>
    async Task QuietAsync()
    {
        do
        {
            _wasBusy = false;
            await pause();
        }
        while (_wasBusy && !_isPageLeft);
    }

    static void Collect()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        // The heaps of Windows also keep what was freed. This hands it back, for all of them.
        var wish = new HeapWish { Version = 1 };
        HeapSetInformation(0, OptimizeResources, ref wish, (nuint)Marshal.SizeOf<HeapWish>());
    }

    const int OptimizeResources = 3;

    struct HeapWish
    {
        public uint Version, Flags;
    }

    [LibraryImport("kernel32.dll")] private static partial int HeapSetInformation(nint heap, int what, ref HeapWish wish, nuint length);
}
