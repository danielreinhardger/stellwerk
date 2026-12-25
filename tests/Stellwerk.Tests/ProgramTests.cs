using Stellwerk.Core.Changes;

namespace Stellwerk.Tests;

/// <summary>What the program does with its arguments, without starting anything.</summary>
public class ProgramTests
{
    const int Failed = 1;

    [Fact]
    public void The_window_opens_without_arguments_and_for_pictures()
    {
        Assert.Null(Program.RunWithoutWindow([]));
        Assert.Null(Program.RunWithoutWindow(["--screenshots", @"C:\somewhere", "Dark"]));
    }

    /// <summary>Any user may start the task for "stop on request", which runs as SYSTEM, with an argument of their choice.</summary>
    [Theory]
    [InlineData("--stop-now")]
    [InlineData("--stop-now", "a", "b")]
    [InlineData("--stop-now", "--screenshots", "x")]
    [InlineData("--stop-idle", "a")]
    [InlineData("--setup", "a")]
    [InlineData("--remove", "a")]
    [InlineData("--ask-remove", "a")]
    [InlineData("--elevated")]
    [InlineData("anything")]
    [InlineData("")]
    public void Unexpected_arguments_never_open_the_window(params string[] arguments) =>
        Assert.Equal(Failed, Program.RunWithoutWindow(arguments));

    [Fact]
    public void A_plan_for_the_helper_is_never_taken_without_its_checksum() =>
        Assert.Equal(Failed, Program.RunWithoutWindow([ElevatedHelper.Switch, "Apply", "plan.json"]));
}
