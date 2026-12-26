using System.Runtime.InteropServices;

namespace Stellwerk.Shell;

/// <summary>
/// Gives memory back after someone has gone to another page. Almost all of it is memory of Windows: the controls of a page. .NET lets go
/// of them when it cleans up, but it does not see how much they hold, so it would not hurry. What .NET needs itself stays small without
/// this, see Gen0MaxBudget in Stellwerk.csproj.
/// </summary>
/// <param name="collect">Takes about as long as drawing one picture, and everything else waits meanwhile.</param>
/// <param name="pause">Passes the time in which the new page comes in.</param>
public sealed partial class Tidying(Action collect, Func<Task> pause)
{
    /// <summary>The first lets go of the controls, and only the second finds what they had held.</summary>
    internal const int Rounds = 2;

    bool _isAsked, _isBusy;

    public Tidying() : this(Collect, () => Task.Delay(TimeSpan.FromSeconds(1))) { }

    /// <summary>
    /// Call it when a page was left, and again when the new one has loaded. It does not wait for a quiet moment: someone who goes through
    /// the pages quickly would otherwise have all of them in memory at once.
    /// </summary>
    public async Task TidyAsync()
    {
        _isAsked = true;
        if (_isBusy) return;
        _isBusy = true;
        while (_isAsked)
        {
            _isAsked = false;
            for (var round = 0; round < Rounds; round++)
            {
                await pause();
                collect();
            }
        }
        _isBusy = false;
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
