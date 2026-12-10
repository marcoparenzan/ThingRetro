using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaConversionOptionsTests
{
    public static TheoryData<string> Modes => new(MariaModeCodec.Modes);
    static RgbImage Gradient(string mode)
    {
        int width = MariaModeCodec.Width(mode) * MariaModeCodec.Scale(mode) * 3;
        var image = new RgbImage(width, 16);
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < width; x++)
        {
            uint value = (uint)((x * 13 + y * 17) % 256);
            image[x, y] = 0xff000000 | value << 16 | value << 8 | value;
        }
        return image;
    }
    [Theory, MemberData(nameof(Modes))]
    public void DefaultsAreExactIncludingStatisticsAndJson(string mode)
    {
        var converter = new MariaImageConverter(); var image = Gradient(mode);
        image[0, 0] = 0x00785634;
        var legacy = converter.Convert(image, mode);
        var explicitDefaults = converter.Convert(image, mode, new());
        Assert.Equal(legacy.Tiles.Json(), explicitDefaults.Tiles.Json());
        Assert.Equal(legacy.ChangedPairs, explicitDefaults.ChangedPairs);
        Assert.Equal(legacy.Columns, explicitDefaults.Columns); Assert.Equal(legacy.Rows, explicitDefaults.Rows);
    }
    [Theory, MemberData(nameof(Modes))]
    public void EveryOptionCombinationIsDeterministicAndRepresentable(string mode)
    {
        var converter = new MariaImageConverter(); var image = Gradient(mode);
        byte[] before = Png.Write(image);
        foreach (bool dither in new[] { false, true }) foreach (bool palette in new[] { false, true })
        {
            var options = new MariaConversionOptions { Brightness = 17, Contrast = 1.25, FloydSteinberg = dither, ApproximatePalette = palette };
            var a = converter.Convert(image, mode, options); var b = converter.Convert(image, mode, options);
            Assert.Equal(a.Tiles.Json(), b.Tiles.Json()); Assert.Equal(a.ChangedPairs, b.ChangedPairs);
            a.Tiles.Validate(); Assert.Equal(mode, a.Tiles.Mode);
            foreach (byte[] tile in a.Tiles.Tiles) Assert.Equal(tile, MariaTileSet.Encode(MariaTileSet.Decode(tile, mode), mode));
            Assert.Equal(before, Png.Write(image));
        }
    }
    [Theory, MemberData(nameof(Modes))]
    public void BrightnessContrastAndDitherAreEffective(string mode)
    {
        var converter = new MariaImageConverter(); var image = Gradient(mode);
        var plain = converter.Convert(image, mode, new() { Brightness = 1 });
        var dither = converter.Convert(image, mode, new() { Brightness = 1, FloydSteinberg = true });
        Assert.NotEqual(plain.Tiles.Json(), dither.Tiles.Json());
        var dark = converter.Convert(image, mode, new() { Brightness = -255 });
        Assert.All(dark.Tiles.Tiles, tile => Assert.Equal(new byte[8], tile));
        var light = converter.Convert(image, mode, new() { Brightness = 255 });
        Assert.NotEqual(dark.Tiles.Json(), light.Tiles.Json());
        var constant = converter.Convert(image, mode, new() { Contrast = 0 });
        var other = Gradient(mode);
        for (int y = 0; y < other.Height; y++) for (int x = 0; x < other.Width; x++) other[x, y] = 0xffabcdef;
        Assert.Equal(constant.Tiles.Json(), converter.Convert(other, mode, new() { Contrast = 0 }).Tiles.Json());
    }
    [Theory, MemberData(nameof(Modes))]
    public void AdvancedTransparencyIsBackgroundAndDoesNotInferHiddenRgb(string mode)
    {
        var image = Gradient(mode);
        var options = new MariaConversionOptions { Brightness = 255, Contrast = 4, FloydSteinberg = true, ApproximatePalette = true };
        var converter = new MariaImageConverter();
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++) image[x, y] = 0x7f123456;
        var all = converter.Convert(image, mode, options);
        Assert.All(all.Tiles.Tiles, tile => Assert.Equal(new byte[8], tile));
        Assert.Equal(new MariaTileSet().Colors, all.Tiles.Colors);
        Assert.Equal(0, all.ChangedPairs);
        for (int y = 0; y < image.Height; y++) for (int x = 1; x < image.Width; x += 2) image[x, y] = 0xff123456;
        var mixed = converter.Convert(image, mode, options);
        int width = mixed.Tiles.DisplayWidth;
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x += 2)
        {
            byte data = mixed.Tiles.Tiles[y / 8 * mixed.Columns + x / width][y % 8];
            Assert.Equal(0, MariaModeCodec.RegisterIndex(data, x % width / MariaModeCodec.Scale(mode), 0, mode) & 3);
        }
    }
    [Theory, MemberData(nameof(Modes))]
    public void PaletteHistogramSelectsNearestHardwareForegroundAndKeepsBackground(string mode)
    {
        var image = Gradient(mode);
        uint color = (uint)ThingVCS.Maria.ApproximateArgb(0x4a);
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++) image[x, y] = color;
        var result = new MariaImageConverter().Convert(image, mode, new() { ApproximatePalette = true });
        Assert.Equal(0, result.Tiles.Colors[0]);
        Assert.Contains(result.Tiles.Colors, value => (uint)ThingVCS.Maria.ApproximateArgb(value) == color);
        // Packed modes can require different palette slots within one byte; histogram inference is not a slot-layout optimizer.
        if (mode is "160A" or "160B" or "320A") Assert.Equal(0, result.ChangedPairs);
        if (mode == "320A") Assert.Equal(color, (uint)ThingVCS.Maria.ApproximateArgb(result.Tiles.Colors[2]));
    }
    [Theory]
    [InlineData(-256, 1)] [InlineData(256, 1)] [InlineData(0, -0.01)] [InlineData(0, 4.01)]
    [InlineData(0, double.NaN)] [InlineData(0, double.PositiveInfinity)] [InlineData(0, double.NegativeInfinity)]
    public void InvalidOptionsRejectBeforeWriting(int brightness, double contrast)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("test", folder); byte[] source = Png.Write(Gradient("160A"));
            File.WriteAllBytes(project.FullPath("test.png"), source);
            Assert.Throws<ArgumentOutOfRangeException>(() => new MariaImageConverter().Save(project, "test.png", options: new() { Brightness = brightness, Contrast = contrast }));
            Assert.Single(Directory.GetFiles(folder)); Assert.Equal(source, project.ReadBytes("test.png"));
        }
        finally { Directory.Delete(folder, true); }
    }
    [Theory, MemberData(nameof(Modes))]
    public void AdvancedSavesRetainNonOverwriteAndUniqueCapturePolicy(string mode)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("test", folder); byte[] png = Png.Write(Gradient(mode));
            File.WriteAllBytes(project.FullPath("test.png"), png);
            var converter = new MariaImageConverter(); var options = new MariaConversionOptions { FloydSteinberg = true, ApproximatePalette = true };
            var first = converter.Save(project, "test.png", mode, options); string json = project.ReadText(first.Path);
            Assert.Throws<IOException>(() => converter.Save(project, "test.png", mode, options));
            var second = CaptureAssetWriter.Save(project, "test.png", mode, converter, options: options);
            Assert.Contains("-1.maria.json", second.Path);
            Assert.Equal(json, project.ReadText(first.Path)); Assert.Equal(png, project.ReadBytes("test.png"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
