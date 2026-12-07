using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class CaptureImageFitTests
{
    [Theory]
    [InlineData("160A", 8, 144, 112)]
    [InlineData("160B", 4, 100, 80)]
    [InlineData("320A", 8, 144, 112)]
    [InlineData("320B", 4, 100, 80)]
    [InlineData("320C", 8, 144, 112)]
    [InlineData("320D", 4, 100, 80)]
    public void WholeMonitorFitsActualDisplayGeometryAndProducesUniquePreviewableAssets(string mode, int displayWidth, int width, int height)
    {
        Assert.Equal(displayWidth, MariaModeCodec.Width(mode) * MariaModeCodec.Scale(mode));
        var dimensions = CaptureImageFit.Plan(320, 242, mode);
        Assert.Equal(width, dimensions.Width); Assert.Equal(height, dimensions.Height);
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var project = new Project("test", root);
            var image = new RgbImage(320, 242);
            for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++)
                image[x, y] = (x + y) % 3 == 0 ? 0x00123456u : 0xff86aaccu;
            byte[] png = Png.Write(image);
            File.WriteAllBytes(project.FullPath("monitor.png"), png);
            var converter = new MariaImageConverter();
            Assert.Throws<InvalidDataException>(() => converter.Convert(image, mode));
            Assert.Throws<InvalidDataException>(() => CaptureAssetWriter.Save(project, "monitor.png", mode, converter));
            var prepared = CaptureAssetWriter.PrepareFit(project, "monitor.png", mode);
            Assert.Single(Directory.GetFiles(root)); // Preparing/abandoning the confirmation writes nothing.
            var first = CaptureAssetWriter.Save(project, prepared, converter);
            byte[] firstBytes = project.ReadBytes(first.Path);
            var second = CaptureAssetWriter.Save(project, "monitor.png", mode, converter, fitToConverter: true);
            Assert.NotEqual(first.Path, second.Path);
            Assert.Equal(firstBytes, project.ReadBytes(first.Path));
            Assert.Equal(firstBytes, project.ReadBytes(second.Path));
            Assert.Equal(png, project.ReadBytes("monitor.png"));
            Assert.InRange(first.Result.Columns, 1, 31);
            Assert.InRange(first.Result.Rows, 1, 30);
            Assert.InRange(first.Result.Tiles.Tiles.Count, 1, 256);
            Assert.Equal(width, first.Result.Columns * displayWidth);
            Assert.Equal(height, first.Result.Rows * 8);
            Assert.NotEmpty(new MariaPreviewBuilder().Build(first.Result.Tiles, "Monitor"));
            Assert.Equal(converter.Convert(CaptureImageFit.Resize(image, dimensions), mode).Tiles.Json(), first.Result.Tiles.Json());
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void CenterNearestNeighborPreservesExactArgbIncludingTransparency()
    {
        var image = new RgbImage(4, 4, Enumerable.Range(0, 16).Select(i => (uint)(i * 0x10101)).ToArray());
        image[1, 1] = 0x7f123456; image[3, 1] = 0x80123456; image[1, 3] = 0x00123456; image[3, 3] = 0xffabcdef;
        var resized = CaptureImageFit.Resize(image, new(4, 4, 2, 2));
        Assert.Equal(new uint[] { 0x7f123456, 0x80123456, 0x00123456, 0xffabcdef }, resized.Pixels);
    }

    [Theory]
    [InlineData("160A")]
    [InlineData("160B")]
    [InlineData("320A")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public void TransparentMonitorConvertsToBackgroundAndAllLimitsAreHonored(string mode)
    {
        var image = new RgbImage(320, 242, Enumerable.Repeat(0x00123456u, 320 * 242).ToArray());
        var converter = new MariaImageConverter();
        var transparent = converter.Convert(CaptureImageFit.Resize(image, CaptureImageFit.Plan(320, 242, mode)), mode);
        Assert.All(transparent.Tiles.Tiles, tile => Assert.All(tile, b => Assert.Equal((byte)0, b)));
        int tileWidth = MariaModeCodec.Width(mode) * MariaModeCodec.Scale(mode);
        foreach (var (w, h) in new[] { (320, 240), (32 * tileWidth, 8), (tileWidth, 248), (1, 1), (7, 9), (16000, 9000), (tileWidth * 16, 128) })
        {
            var plan = CaptureImageFit.Plan(w, h, mode);
            Assert.Equal(0, plan.Width % tileWidth); Assert.Equal(0, plan.Height % 8);
            Assert.InRange(plan.Width / tileWidth, 1, 31); Assert.InRange(plan.Height / 8, 1, 30);
            Assert.InRange(plan.Width / tileWidth * (plan.Height / 8), 1, 256);
            Assert.True(plan.Width <= Math.Max(w, tileWidth)); Assert.True(plan.Height <= Math.Max(h, 8));
        }
        var unchanged = CaptureImageFit.Plan(tileWidth * 16, 128, mode);
        Assert.False(unchanged.Resized); // Exact 256-tile boundary remains intact.
        var aligned = new RgbImage(tileWidth * 16, 128);
        Assert.Same(aligned, CaptureImageFit.Resize(aligned, unchanged));
        // Strict converter allows shapes that the preview rejects; fitting must address both caps.
        var tooWide = converter.Convert(new RgbImage(32 * tileWidth, 8), mode);
        Assert.Throws<InvalidDataException>(() => new MariaPreviewBuilder().Build(tooWide.Tiles, "Too wide"));
        Assert.NotEmpty(new MariaPreviewBuilder().Build(converter.Convert(new RgbImage(unchanged.Width, unchanged.Height), mode).Tiles, "Boundary"));
    }

    [Fact]
    public void InvalidModeAndGeometryAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => CaptureImageFit.Plan(320, 242, "invalid"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CaptureImageFit.Plan(0, 242, "160A"));
        Assert.Throws<ArgumentException>(() => CaptureImageFit.Resize(new RgbImage(8, 8), new(16, 8, 8, 8)));
    }
}
