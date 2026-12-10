using ThingVCS;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class Maria320ConversionTests
{
    [Fact]
    public void AlternatingPixelsAreNotMerged()
    {
        var image = new RgbImage(16, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 16; x++)
            image[x,y] = (uint)Maria.ApproximateArgb(x % 2 == 0 ? (byte)0 : (byte)0x86);
        var result = new MariaImageConverter().Convert(image, "320A");
        Assert.Equal("320A", result.Tiles.Mode);
        Assert.Equal(2, result.Columns);
        Assert.Equal(0, result.ChangedPairs);
        Assert.All(result.Tiles.Tiles, t => Assert.All(t, b => Assert.Equal(0x55, b)));
    }
    [Fact]
    public void TransparencyMapsToBackgroundAndInvalidModeIsRejected()
    {
        var image = new RgbImage(8,8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) image[x,y] = 0x0086ffff;
        Assert.All(new MariaImageConverter().Convert(image, "320A").Tiles.Tiles[0], b => Assert.Equal(0, b));
        Assert.Throws<InvalidDataException>(() => new MariaImageConverter().Convert(image, "Unknown"));
        Assert.Throws<InvalidDataException>(() => new MariaImageConverter().Convert(new RgbImage(7,8), "320A"));
    }
}
