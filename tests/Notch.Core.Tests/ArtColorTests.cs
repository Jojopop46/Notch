using Notch.Core;

namespace Notch.Core.Tests;

public class ArtColorTests
{
    // Píxeles en formato BGRA, como los entrega WPF.
    static byte[] Pixels(params (byte R, byte G, byte B, int Count)[] runs) =>
        runs.SelectMany(r => Enumerable.Repeat(new byte[] { r.B, r.G, r.R, 255 }, r.Count).SelectMany(x => x)).ToArray();

    [Fact]
    public void SolidRed_GivesRed()
    {
        var (r, g, b) = ArtColor.Pick(Pixels((200, 20, 20, 100)))!.Value;
        Assert.True(r > 150 && g < 60 && b < 60);
    }

    [Fact]
    public void MostlyGrayWithBlue_GivesBlue()
    {
        var (r, g, b) = ArtColor.Pick(Pixels((128, 128, 128, 900), (30, 60, 220, 100)))!.Value;
        Assert.True(b > r && b > g);
    }

    [Fact]
    public void DarkColor_IsBrightenedToBeVisible()
    {
        var (r, g, b) = ArtColor.Pick(Pixels((60, 10, 10, 100)))!.Value;
        Assert.True(Math.Max(r, Math.Max(g, b)) >= 180);
    }

    [Fact]
    public void GrayscaleOrEmpty_GivesNull()
    {
        Assert.Null(ArtColor.Pick(Pixels((128, 128, 128, 100), (0, 0, 0, 50), (255, 255, 255, 50))));
        Assert.Null(ArtColor.Pick([]));
    }
}
