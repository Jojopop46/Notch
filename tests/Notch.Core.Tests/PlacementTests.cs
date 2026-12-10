using Notch.Core;

namespace Notch.Core.Tests;

public class PlacementTests
{
    [Fact]
    public void Centers_OnScreen() => Assert.Equal(620, Placement.Left(0, 1536, 296, 0));

    [Fact]
    public void Centers_OnSecondMonitorToTheLeft() => Assert.Equal(-1920 + 820, Placement.Left(-1920, 1920, 280, 0));

    [Fact]
    public void AppliesOffset() => Assert.Equal(720, Placement.Left(0, 1536, 296, 100));

    [Fact]
    public void Offset_NeverPushesItOffScreen()
    {
        Assert.Equal(1536 - 296, Placement.Left(0, 1536, 296, 5000));
        Assert.Equal(0, Placement.Left(0, 1536, 296, -5000));
    }

    [Fact]
    public void WiderThanScreen_AlignsLeft() => Assert.Equal(0, Placement.Left(0, 800, 1000, 0));

    [Fact]
    public void Aligns_LeftAndRight_WithOffset()
    {
        Assert.Equal(0, Placement.Left(0, 1536, 296, 0, "left"));
        Assert.Equal(1536 - 296, Placement.Left(0, 1536, 296, 0, "right"));
        Assert.Equal(1536 - 296 - 50, Placement.Left(0, 1536, 296, -50, "right"));
        Assert.Equal(-1920, Placement.Left(-1920, 1920, 296, -100, "left")); // no se sale
    }

    [Theory]
    [InlineData(100, 50, "top", "left")]
    [InlineData(960, 10, "top", "center")]
    [InlineData(1800, 1000, "bottom", "right")]
    [InlineData(-1000, 900, "bottom", "center")] // monitor a la izquierda
    public void Snap_PicksNearestEdgeAndThird(int x, int y, string edge, string align)
    {
        var left = x < 0 ? -1920 : 0;
        Assert.Equal((edge, align), Placement.Snap(x, y, left, 0, 1920, 1080));
    }
}
