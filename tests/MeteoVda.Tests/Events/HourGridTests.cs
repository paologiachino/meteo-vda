using MeteoVda.Web.Events;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class HourGridTests
{
    [Fact]
    public void An_hour_not_measured_is_null_and_never_zero()
    {
        var grid = Grid(0.1, null, 0);

        Assert.Equal((At(0), 3), (grid.First, grid.Count));
        Assert.Equal([0.1m, null, 0m], Enumerable.Range(0, 3).Select(i => grid[grid.HourAt(i)]));
        Assert.Null(grid[At(-1)]);
        Assert.Null(grid[At(3)]);
    }

    [Fact]
    public void It_can_be_empty()
    {
        var grid = HourGrid.Of([]);

        Assert.Equal(0, grid.Count);
        Assert.Null(grid[At(0)]);
    }
}
