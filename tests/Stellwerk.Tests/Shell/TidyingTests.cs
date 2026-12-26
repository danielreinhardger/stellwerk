using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class TidyingTests
{
    int _collected, _pauses;
    Action _duringPause = () => { };

    Tidying Tidying() => new(() => _collected++, () =>
    {
        _pauses++;
        _duringPause();
        return Task.CompletedTask;
    });

    /// <summary>The first round lets go of what the window had, and only the second finds that it is free.</summary>
    [Fact]
    public async Task Memory_is_given_back_in_two_rounds_with_a_pause_before_each()
    {
        var order = "";
        await new Tidying(() => order += "c", () =>
        {
            order += "p";
            return Task.CompletedTask;
        }).TidyAsync();
        Assert.Equal("pcpc", order);
    }

    /// <summary>Someone who goes through the pages quickly would otherwise have all of them in memory at once.</summary>
    [Fact]
    public async Task The_next_page_does_not_put_it_off()
    {
        var tidying = Tidying();
        _duringPause = () =>
        {
            if (_pauses == 1) _ = tidying.TidyAsync();
            else Assert.True(_collected > 0);
        };
        await tidying.TidyAsync();
        Assert.Equal((2 * Stellwerk.Shell.Tidying.Rounds, 2 * Stellwerk.Shell.Tidying.Rounds), (_collected, _pauses));
    }

    [Fact]
    public async Task Whatever_is_asked_meanwhile_is_done_once_more_and_not_once_each()
    {
        var tidying = Tidying();
        _duringPause = () =>
        {
            if (_pauses > 1) return;
            for (var page = 0; page < 5; page++) _ = tidying.TidyAsync();
        };
        await tidying.TidyAsync();
        Assert.Equal(2 * Stellwerk.Shell.Tidying.Rounds, _collected);
        await tidying.TidyAsync();
        Assert.Equal(3 * Stellwerk.Shell.Tidying.Rounds, _collected);
    }
}
