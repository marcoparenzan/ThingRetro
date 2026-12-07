using ThingMOS.Asm;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class MariaAssetExportTests
{
    [Theory]
    [InlineData("160A", 0x40)]
    [InlineData("320A", 0x43)]
    public void LayoutConstantsAssemble(string mode, int ctrl)
    {
        var tiles = new MariaTileSet { Mode = mode, Columns = 2, Tiles = [new byte[8], new byte[8], new byte[8]] };
        var assembled = Assembler.Assemble(MariaAssetExporter.LayoutInclude(tiles, "gfx_test") + "*=$c000\n.byte gfx_test_ctrl, gfx_test_scanlines, gfx_test_row_stride\n");
        Assert.Equal(new byte[] { (byte)ctrl, 16, 2 }, assembled.Bytes);
    }
    [Fact]
    public void ScanlineDataIsInterleavedAndLastRowPadded()
    {
        var tiles = new MariaTileSet { Columns = 2, Tiles = [Enumerable.Range(1,8).Select(i => (byte)i).ToArray(), Enumerable.Range(11,8).Select(i => (byte)i).ToArray(), Enumerable.Repeat((byte)99,8).ToArray()] };
        var rows = MariaAssetExporter.DisplayRows(tiles);
        Assert.Equal(32, rows.Length);
        for (int y = 0; y < 8; y++)
        {
            Assert.Equal(y + 1, rows[y * 2]); Assert.Equal(y + 11, rows[y * 2 + 1]);
            Assert.Equal(99, rows[16 + y * 2]); Assert.Equal(0, rows[17 + y * 2]);
        }
    }
    [Fact]
    public void PrefixIsSafeAndInvalidIdentifiersAreRejected()
    {
        Assert.Equal("gfx_my_tiles_320a", MariaAssetExporter.Prefix("gfx/my-tiles.320a.maria.json"));
        Assert.Throws<ArgumentException>(() => MariaAssetExporter.LayoutInclude(new(), "bad-name"));
    }
}
