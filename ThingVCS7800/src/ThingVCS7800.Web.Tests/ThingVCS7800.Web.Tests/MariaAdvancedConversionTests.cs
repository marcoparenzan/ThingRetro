using ThingVCS;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaAdvancedConversionTests
{
    [Theory]
    [InlineData("160B")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public void ConversionPreservesARepresentableRenderedRow(string mode)
    {
        var reference = new MariaTileSet { Mode = mode, Tiles = [Enumerable.Repeat((byte)0xa5, 8).ToArray()] };
        var image = new RgbImage(reference.DisplayWidth, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < image.Width; x++)
            image[x, y] = (uint)Maria.ApproximateArgb(reference.PixelColor(0xa5, x / MariaModeCodec.Scale(mode), 0));
        var result = new MariaImageConverter().Convert(image, mode);
        Assert.Equal(0, result.ChangedPairs);
        Assert.Equal(mode, result.Tiles.Mode);
        for (int y = 0; y < 8; y++) for (int x = 0; x < image.Width; x++)
            Assert.Equal(image[x, y], (uint)Maria.ApproximateArgb(result.Tiles.PixelColor(result.Tiles.Tiles[0][y], x / MariaModeCodec.Scale(mode), 0)));
    }

    [Theory]
    [InlineData("160B")]
    [InlineData("320B")]
    [InlineData("320D")]
    public void ExtendedHeadersFitMaximumHeight(string mode)
    {
        var tiles = new MariaTileSet { Mode = mode, Columns = 1, Tiles = Enumerable.Range(0, 30).Select(_ => new byte[8]).ToList() };
        var layout = MariaDisplayLayout.Generate(tiles);
        Assert.True(layout.Lists.Address + layout.Lists.Bytes.Length <= layout.Graphics.Address);
        Assert.Equal(0xc0, layout.Lists.Bytes[1]);
        Assert.Contains("wide_write = $0001", MariaAssetExporter.LayoutInclude(tiles, "gfx"));
    }
}
