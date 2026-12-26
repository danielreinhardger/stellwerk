using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class TidyingTests
{
    long _allocated;
    int _collected, _pauses;
    Action _duringPause = () => { };

    Tidying Tidying() => new(() => _allocated, () => _collected++, () =>
    {
        _pauses++;
        _duringPause();
        return Task.CompletedTask;
    });

    [Fact]
    public async Task Memory_is_given_back_once_enough_has_come_together()
    {
        var tidying = Tidying();
        await tidying.AfterWorkAsync();
        Assert.Equal((0, 0), (_collected, _pauses));

        _allocated = Stellwerk.Shell.Tidying.WorthIt;
        await tidying.AfterWorkAsync();
        await tidying.AfterWorkAsync();     // nothing new since then
        Assert.Equal(1, _collected);

        _allocated *= 2;
        await tidying.AfterWorkAsync();
        Assert.Equal(2, _collected);
    }

    /// <summary>It interrupts everything for a moment, which would be seen in an animation or while scrolling.</summary>
    [Fact]
    public async Task It_waits_until_nothing_moves_any_more()
    {
        var tidying = Tidying();
        _allocated = Stellwerk.Shell.Tidying.WorthIt;
        _duringPause = () =>
        {
            Assert.Equal(0, _collected);
            if (_pauses < 3) _ = tidying.AfterWorkAsync();      // the window was busy again
        };
        await tidying.AfterWorkAsync();
        Assert.Equal((1, 3), (_collected, _pauses));
    }
}
