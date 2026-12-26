using Stellwerk.Common;

namespace Stellwerk.Tests.Common;

public class PageColumnTests
{
    [Theory]
    [InlineData(500, 428)]
    [InlineData(1072, 1000)]
    [InlineData(1443, 1000)]
    [InlineData(50, 0)]
    [InlineData(double.PositiveInfinity, 1000)]
    public void The_column_leaves_room_at_the_sides_and_does_not_grow_without_end(double room, double width) =>
        Assert.Equal(width, PageColumn.WidthIn(room));
}
