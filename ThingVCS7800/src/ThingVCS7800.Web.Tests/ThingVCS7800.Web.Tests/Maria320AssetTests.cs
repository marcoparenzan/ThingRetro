using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class Maria320AssetTests
{
    [Fact]
    public void EveryByteRoundTrips()
    {
        for (int i = 0; i < 256; i++)
        {
            byte[] tile = Enumerable.Repeat((byte)i, 8).ToArray();
            Assert.Equal(tile, MariaTileSet.Encode(MariaTileSet.Decode(tile, "320A"), "320A"));
        }
    }
    [Fact]
    public void TransformsAndFillUseEightPixelWidth()
    {
        var pixels = MariaTileSet.Decode([128, 0, 0, 0, 0, 0, 0, 0], "320A");
        var mirror = MariaTileSet.Transform(pixels, "mirror", mode: "320A");
        Assert.Equal(1, mirror[7]);
        Assert.Equal(pixels, MariaTileSet.Transform(mirror, "mirror", mode: "320A"));
        MariaTileSet.Fill(pixels, 7, 7, 1, "320A");
        Assert.All(pixels, p => Assert.Equal(1, p));
    }
    [Fact]
    public void PreviewRunsIn320ModeWithPaletteEntryTwo()
    {
        var tiles = new MariaTileSet { Mode = "320A", Tiles = [Enumerable.Repeat((byte)255, 8).ToArray()] };
        using var session = new WebSession();
        session.Load(new MariaPreviewBuilder().Build(tiles, "320"), "320", false);
        for (int i = 0; i < 4; i++) session.Step();
        session.Present();
        Assert.Equal(0, Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip).TruncatedLines);
        int expected = Maria.ApproximateArgb(tiles.Colors[2]);
        Assert.Contains(Enumerable.Range(0, session.Frame.Length / 4),
            i => session.Frame[i * 4] == (byte)(expected >> 16)
                && session.Frame[i * 4 + 1] == (byte)(expected >> 8)
                && session.Frame[i * 4 + 2] == (byte)expected);
    }
}
