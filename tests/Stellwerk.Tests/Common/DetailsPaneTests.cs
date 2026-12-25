using Stellwerk.Common;

namespace Stellwerk.Tests.Common;

public class DetailsPaneTests
{
    [Fact]
    public async Task Nothing_is_looked_up_before_it_is_opened()
    {
        var questions = 0;
        var pane = new DetailsPane(() =>
        {
            Interlocked.Increment(ref questions);
            return [new("File", "a.exe")];
        });
        Assert.Equal(0, questions);
        pane.IsOpen = true;
        await pane.RefreshAsync();
        Assert.Equal([new Fact("File", "a.exe")], pane.Facts);
    }

    [Fact]
    public async Task The_same_answer_is_not_drawn_again()
    {
        var pane = new DetailsPane(() => [new("File", "a.exe")]);
        await pane.RefreshAsync();
        var first = pane.Facts;
        await pane.RefreshAsync();
        Assert.Same(first, pane.Facts);
    }

    [Fact]
    public async Task A_failure_becomes_the_answer()
    {
        var pane = new DetailsPane(() => throw new InvalidOperationException("winget is missing"));
        await pane.RefreshAsync();
        Assert.Equal([new Fact("Not available", "winget is missing")], pane.Facts);
    }
}
