using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaConversionTests
{
    [Fact]
    public void ExactPaletteColorsProduceRowMajorTilesWithoutQuantization()
    {
        var image = new RgbImage(16, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 16; x++) image[x, y] = (uint)ThingVCS.Maria.ApproximateArgb(x < 8 ? (byte)0x36 : (byte)0x86);
        var result = new MariaImageConverter().Convert(image);
        Assert.Equal(2, result.Columns); Assert.Equal(1, result.Rows);
        Assert.Equal(0, result.ChangedPairs);
        Assert.Equal(Enumerable.Repeat((byte)0x55, 8), result.Tiles.Tiles[0]);
        Assert.Equal(Enumerable.Repeat((byte)0xAA, 8), result.Tiles.Tiles[1]);
        Assert.Equal(2, MariaTileSet.Parse(result.Tiles.Json()).Columns);
    }
    [Fact]
    public void TransparentPixelsMapToCodeZero()
    {
        var result = new MariaImageConverter().Convert(new RgbImage(8, 8, Enumerable.Repeat(0x00123456u, 64).ToArray()));
        Assert.Equal(new byte[8], result.Tiles.Tiles[0]);
    }
    [Fact]
    public void NonPalettePairsAreReported()
    {
        var image = new RgbImage(8, 8, Enumerable.Repeat(0xFF123456u, 64).ToArray());
        Assert.Equal(32, new MariaImageConverter().Convert(image).ChangedPairs);
    }
    [Theory]
    [InlineData(7, 8)]
    [InlineData(8, 7)]
    [InlineData(136, 128)]
    public void UnsupportedDimensionsAreRejectedWithoutCropping(int width, int height) => Assert.Throws<InvalidDataException>(() => new MariaImageConverter().Convert(new RgbImage(width, height)));
    [Fact]
    public void ConversionPreservesSourceAndRefusesExistingAsset()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("test", folder);
            byte[] png = Png.Write(new RgbImage(8, 8));
            File.WriteAllBytes(project.FullPath("test.png"), png);
            var converter = new MariaImageConverter();
            var converted = converter.Save(project, "test.png");
            Assert.Equal("test.maria.json", converted.Path);
            Assert.Equal(png, project.ReadBytes("test.png"));
            Assert.Throws<IOException>(() => converter.Save(project, "test.png"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
