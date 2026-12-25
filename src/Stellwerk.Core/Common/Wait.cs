using System.Diagnostics;

namespace Stellwerk.Core.Common;

public static class Wait
{
    static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(1);

    /// <summary>For things that report success before they have finished. False when it has not happened in that time.</summary>
    public static bool Until(Func<bool> hasHappened, TimeSpan patience)
    {
        var waited = Stopwatch.StartNew();
        while (!hasHappened())
        {
            if (waited.Elapsed >= patience) return false;
            Thread.Sleep(BetweenLooks < patience ? BetweenLooks : patience);
        }
        return true;
    }
}
