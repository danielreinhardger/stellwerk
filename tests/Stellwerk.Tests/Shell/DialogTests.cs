using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class DialogTests
{
    readonly Dialog _dialog = new();

    static Question Ask(string title) => new(title, "", "Yes", []);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_answer_reaches_who_asked_and_closes_the_question(bool yes)
    {
        var question = Ask("Sure?");
        var answer = _dialog.AskAsync(question);
        Assert.Same(question, _dialog.Question);
        Assert.False(answer.IsCompleted);
        _dialog.Answer(yes);
        Assert.Null(_dialog.Question);
        Assert.Equal(yes, await answer);
    }

    [Fact]
    public async Task A_new_question_answers_the_old_one_with_no()
    {
        var first = _dialog.AskAsync(Ask("First?"));
        var second = _dialog.AskAsync(Ask("Second?"));
        Assert.False(await first);
        Assert.Equal("Second?", _dialog.Question?.Title);
        _dialog.Answer(true);
        Assert.True(await second);
    }

    [Fact]
    public async Task Only_the_first_answer_counts()
    {
        var answer = _dialog.AskAsync(Ask("Sure?"));
        _dialog.Answer(true);
        _dialog.Answer(false);
        Assert.True(await answer);
    }
}
