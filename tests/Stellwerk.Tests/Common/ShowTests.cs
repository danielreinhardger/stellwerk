using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Common;

/// <summary>What bindings call. Styles and pictures need a window, so they are only seen on the pages.</summary>
public class ShowTests
{
    [Theory]
    [InlineData("", Visibility.Collapsed)]
    [InlineData("a", Visibility.Visible)]
    public void Only_text_that_says_something_takes_up_room(string text, Visibility expected) => Assert.Equal(expected, Show.Text(text));

    [Fact]
    public void Things_show_when_they_are_there()
    {
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (Show.Thing(""), Show.Thing(null)));
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (Show.NoThing(""), Show.NoThing(null)));
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (Show.Any(0), Show.Any(1)));
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (Show.Unless(true), Show.Unless(false)));
    }

    /// <summary>The window only understands a few kinds of lists, and says "The parameter is incorrect" to all others.</summary>
    [Fact]
    public void Every_list_becomes_one_that_the_window_understands()
    {
        Assert.Equal(["a", "b"], Assert.IsType<List<object>>(Show.List(new HashSet<string> { "a", "b" })));
        Assert.Null(Show.List(null));
    }

    [Theory]
    [InlineData(Tone.None, InfoBarSeverity.Informational)]
    [InlineData(Tone.Good, InfoBarSeverity.Success)]
    [InlineData(Tone.Warn, InfoBarSeverity.Warning)]
    [InlineData(Tone.Bad, InfoBarSeverity.Error)]
    public void Every_tone_has_its_message(Tone tone, InfoBarSeverity expected) => Assert.Equal(expected, Show.Severity(tone));

    [Theory]
    [InlineData(true, Phase.None, true)]
    [InlineData(false, Phase.None, false)]
    [InlineData(true, Phase.Waiting, false)]
    [InlineData(false, Phase.Working, true)]
    [InlineData(true, Phase.Done, false)]
    public void A_row_stands_out_when_it_is_selected_or_being_changed(bool isSelected, Phase phase, bool expected) =>
        Assert.Equal(expected, ListPage.StandsOut(isSelected, phase));

    [Theory]
    [InlineData(true, Phase.None, Visibility.Visible)]
    [InlineData(false, Phase.None, Visibility.Collapsed)]
    [InlineData(true, Phase.Waiting, Visibility.Collapsed)]
    public void The_check_box_makes_room_for_the_progress(bool canSelect, Phase phase, Visibility expected) =>
        Assert.Equal(expected, ListPage.OffersChoice(canSelect, phase));
}
