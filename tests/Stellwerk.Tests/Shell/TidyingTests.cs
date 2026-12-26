using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class TidyingTests
{
    /// <summary>The first round lets go of what the window had, and only the second finds that it is free.</summary>
    const int Once = 2;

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
        Assert.Equal(Once, _collected);

        _allocated *= 2;
        await tidying.AfterWorkAsync();
        Assert.Equal(2 * Once, _collected);
    }

    /// <summary>What a page takes is mostly memory of Windows, which .NET does not count.</summary>
    [Fact]
    public async Task Memory_of_a_page_is_given_back_when_someone_leaves_it()
    {
        var tidying = Tidying();
        tidying.PageLeft();
        await tidying.AfterWorkAsync();
        await tidying.AfterWorkAsync();
        Assert.Equal(Once, _collected);
    }

    /// <summary>Someone who goes through the pages quickly would otherwise have all of them in memory at once.</summary>
    [Fact]
    public async Task A_page_that_was_left_does_not_wait_until_nothing_moves()
    {
        var tidying = Tidying();
        _duringPause = () => _ = tidying.AfterWorkAsync();
        tidying.PageLeft();
        await tidying.AfterWorkAsync();
        Assert.Equal((Once, 2), (_collected, _pauses));
    }

    [Fact]
    public async Task Leaving_a_page_ends_the_wait_for_a_quiet_moment()
    {
        var tidying = Tidying();
        _allocated = Stellwerk.Shell.Tidying.WorthIt;
        _duringPause = () =>
        {
            _ = tidying.AfterWorkAsync();       // the window is never quiet
            if (_pauses == 3) tidying.PageLeft();
        };
        await tidying.AfterWorkAsync();
        Assert.Equal((2 * Once, 3 + 1 + 2), (_collected, _pauses));
    }

    [Fact]
    public async Task Nobody_is_forgotten_who_leaves_a_page_meanwhile()
    {
        var tidying = Tidying();
        _duringPause = () =>
        {
            if (_pauses == 2) tidying.PageLeft();
        };
        tidying.PageLeft();
        await tidying.AfterWorkAsync();
        Assert.Equal(2 * Once, _collected);
    }

    /// <summary>It interrupts everything for a moment, which would be seen in an animation or while scrolling.</summary>
    [Fact]
    public async Task It_waits_until_nothing_moves_any_more()
    {
        var tidying = Tidying();
        _allocated = Stellwerk.Shell.Tidying.WorthIt;
        _duringPause = () =>
        {
            Assert.Equal(_pauses <= 3 ? 0 : 1, _collected);
            if (_pauses is 1 or 2 or 4) _ = tidying.AfterWorkAsync();       // the window was busy again
        };
        await tidying.AfterWorkAsync();
        Assert.Equal((Once, 5), (_collected, _pauses));
    }
}
