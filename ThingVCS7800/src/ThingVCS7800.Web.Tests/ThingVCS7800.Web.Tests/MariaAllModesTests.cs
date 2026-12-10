using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaAllModesTests
{
    [Theory]
    [InlineData("160A")]
    [InlineData("160B")]
    [InlineData("320A")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public void EveryPackedByteRoundTrips(string mode)
    {
        for (int value = 0; value < 256; value++)
        {
            byte[] tile = Enumerable.Repeat((byte)value, 8).ToArray();
            Assert.Equal(tile, MariaTileSet.Encode(MariaTileSet.Decode(tile, mode), mode));
        }
    }

    [Theory]
    [InlineData("160A")]
    [InlineData("160B")]
    [InlineData("320A")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public void PreviewPixelsAgreeWithRealMaria(string mode)
    {
        var set = new MariaTileSet { Mode = mode, Tiles = [[0xff,0xe4,0x5a,0xa5,0x10,0x01,0x00,0x96]] };
        set.EnablePalettes();
        for (int p = 0; p < 8; p++) for (int c = 1; c < 4; c++) set.Palettes![p][c] = (byte)(p * 16 + c * 2);
        set.ActivePalette = 7;
        using var session = new WebSession();
        session.Load(new MariaPreviewBuilder().Build(set, "modes"), "modes", false);
        for (int i = 0; i < 4; i++) session.Step();
        var maria = Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip);
        Assert.Equal(0, maria.TruncatedLines);
        // The existing core prepares the initial DLL zone twice, then displays the buffered line.
        // The contiguous asset sequence begins at framebuffer row two; this is not a hardware timing claim.
        for (int y = 0; y < 8; y++) for (int x = 0; x < set.DisplayWidth; x++)
            Assert.Equal(set.PixelColor(set.Tiles[0][y], x / MariaModeCodec.Scale(mode), 7), maria.Framebuffer.Span[(y + 2) * Maria.Width + x]);
    }

    [Fact]
    public void Paint320DUpdatesSharedPairBits()
    {
        var pixels = new int[32];
        MariaModeCodec.Paint(pixels, 0, 7, "320D");
        Assert.Equal(6, pixels[1]);
        Assert.Equal(pixels, MariaTileSet.Decode(MariaTileSet.Encode(pixels, "320D"), "320D"));
        pixels[1] = 0;
        Assert.Throws<ArgumentException>(() => MariaTileSet.Encode(pixels, "320D"));
    }

    [Fact]
    public void VersionOneStillLoadsAndSavesAsVersionTwo()
    {
        var legacy = MariaTileSet.Parse("{\"Mode\":\"160A\",\"Tiles\":[\"AAAAAAAAAAA=\"]}");
        Assert.Equal(1, legacy.Version);
        Assert.Contains("\"version\": 2", legacy.Json());
        Assert.Equal(2, MariaTileSet.Parse(legacy.Json()).Version);
    }
}
