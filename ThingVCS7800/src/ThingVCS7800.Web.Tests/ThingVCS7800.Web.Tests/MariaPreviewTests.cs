using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaPreviewTests
{
    [Fact]
    public void GeneratedCartridgeExecutesAndRendersTileThroughMaria()
    {
        var tiles = new MariaTileSet { Tiles = [Enumerable.Repeat((byte)0xAA, 8).ToArray()] };
        byte[] image = new MariaPreviewBuilder().Build(tiles, "test");
        Assert.Equal(128 + 16384, image.Length);
        using var session = new WebSession();
        session.Load(image, "preview", false);
        for (int i = 0; i < 4; i++) session.Step();
        session.Present();
        var maria = Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip);
        Assert.Equal(0, maria.TruncatedLines);
        int expected = Maria.ApproximateArgb(tiles.Colors[2]);
        bool found = false;
        byte[] pixels = session.Frame;
        for (int i = 0; i < pixels.Length; i += 4)
            if (pixels[i] == (byte)(expected >> 16) && pixels[i + 1] == (byte)(expected >> 8) && pixels[i + 2] == (byte)expected) { found = true; break; }
        Assert.True(found, "Tile color must appear in the core framebuffer");
    }
    [Fact]
    public void DisplayRowsContainCorrectPackedTileBytes()
    {
        var tiles = new MariaTileSet { Columns = 2, Tiles = [Enumerable.Repeat((byte)0x55, 8).ToArray(), Enumerable.Repeat((byte)0xFF, 8).ToArray()] };
        var rom = new MariaPreviewBuilder().Build(tiles, "test").AsSpan(128);
        for (int y = 0; y < 8; y++) { Assert.Equal(0x55, rom[0xA00 + y * 2]); Assert.Equal(0xFF, rom[0xA01 + y * 2]); }
        Assert.Equal(30, rom[0x401]); // width two, normal direct header
    }
    [Theory]
    [InlineData(32, 32)]
    [InlineData(1, 31)]
    public void OversizedLayoutIsRejectedInsteadOfCropped(int columns, int count)
    {
        var tiles = new MariaTileSet { Columns = columns, Tiles = Enumerable.Range(0, count).Select(_ => new byte[8]).ToList() };
        Assert.Throws<InvalidDataException>(() => new MariaPreviewBuilder().Build(tiles, "test"));
    }
}
