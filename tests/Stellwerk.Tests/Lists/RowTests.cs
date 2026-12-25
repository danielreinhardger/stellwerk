using Stellwerk.Common;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Lists;

public class RowTests
{
    static readonly RowGroup Group = new("Things");

    [Fact]
    public void Only_a_row_with_a_change_can_be_selected()
    {
        Assert.False(new Row { Group = Group }.CanSelect);
        Assert.True(new Row { Group = Group, Change = () => new() }.CanSelect);
    }

    [Fact]
    public void A_known_size_is_shown_and_an_unknown_one_is_not()
    {
        var row = new Row { Group = Group, Size = 0 };
        Assert.Equal("", row.Meta);
        row.Size = 20 << 20;
        Assert.Equal("20 MB", row.Meta);
    }

    [Fact]
    public void A_batch_shows_its_progress_and_clears_the_last_problem()
    {
        var row = new Row { Group = Group, State = "1.0 → 2.0", Tone = Tone.Warn, Problem = "Did not work last time." };
        row.Show(Phase.Waiting, "Waiting");
        Assert.Equal((Phase.Waiting, "Waiting", Tone.None, ""), (row.Phase, row.State, row.Tone, row.Problem));
        row.Show(Phase.Working, "Downloading");
        Assert.Equal((Phase.Working, "Downloading", Tone.None), (row.Phase, row.State, row.Tone));
        row.Show(Phase.Failed, "Failed");
        Assert.Equal(Tone.Bad, row.Tone);
        row.Show(Phase.Done, "Done");
        Assert.Equal(Tone.Good, row.Tone);
    }
}
