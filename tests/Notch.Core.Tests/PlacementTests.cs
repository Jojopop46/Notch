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
}
