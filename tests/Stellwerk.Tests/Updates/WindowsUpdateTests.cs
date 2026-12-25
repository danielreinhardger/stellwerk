using Stellwerk.Core.Updates;

namespace Stellwerk.Tests.Updates;

public class WindowsUpdateTests
{
    static readonly WindowsUpdateState Nothing = new([], RebootRequired: false, "26H1");

    [Fact]
    public async Task Everyone_shares_one_answer()
    {
        var asked = 0;
        var updates = new SharedWindowsUpdate(() =>
        {
            asked++;
            return Nothing;
        });
        Assert.Same(Nothing, (await updates.AskAsync()).State);
        Assert.Same(Nothing, (await updates.AskAsync()).State);
        Assert.Equal(1, asked);
        await updates.AskAsync(again: true);
        Assert.Equal(2, asked);
    }

    [Fact]
    public async Task A_question_that_is_still_open_is_not_asked_twice()
    {
        using var answer = new ManualResetEventSlim();
        var updates = new SharedWindowsUpdate(() =>
        {
            Assert.True(answer.Wait(5000));
            return Nothing;
        });
        var first = updates.AskAsync();
        Assert.Same(first, updates.AskAsync(again: true));
        answer.Set();
        Assert.Null((await first).Problem);
    }

    [Fact]
    public async Task A_failure_becomes_a_reason()
    {
        var updates = new SharedWindowsUpdate(() => throw new InvalidOperationException("no network"));
        Assert.Equal(new WindowsUpdateAnswer(null, "no network"), await updates.AskAsync());
    }

    [Fact]
    public void Explains_known_errors_and_keeps_the_code_of_others()
    {
        const string inThisOrder = @"\(0x800F081F\).*DISM /Online /Cleanup-Image /RestoreHealth.*last step.*repair install";
        Assert.Matches(inThisOrder, WindowsUpdate.Explain("0x800F081F"));
        Assert.Equal("Failed last time (0x80070005).", WindowsUpdate.Explain("0x80070005"));
        var failing = new PendingUpdate("B", Optional: false, "0x80070005");
        Assert.Same(failing, (Nothing with { Pending = [new("A", Optional: false, null), failing] }).Failing);
    }
}
