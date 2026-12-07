using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class MariaDisplayLayoutTests
{
    [Fact]
    public void HolesAreSkippedAndBytesRemainCorrect()
    {
        var tiles = new MariaTileSet { Tiles = [Enumerable.Repeat((byte)0xaa,8).ToArray()] };
        var layout = MariaDisplayLayout.Generate(tiles, new(GraphicsAddress:0x87ff,FixedBank:7,GraphicsBank:1,Holey:1));
        Assert.Equal(0xaa,layout.Graphics.Bytes[0]);
        for (int line = 0; line < 8; line++)
        {
            int address = layout.Lists.Bytes[line*6] | layout.Lists.Bytes[line*6+2] << 8;
            Assert.NotEqual(0x8800,address & 0x8800);
            Assert.Equal(0xaa,layout.Graphics.Bytes[address-layout.Graphics.Address]);
        }
        Assert.Equal(1,layout.Graphics.Bank); Assert.Equal(7,layout.Dll.Bank);
        Assert.Equal(0x20,layout.Dll.Bytes[0]);
    }
    [Theory]
    [InlineData(0xc400,0xca00,0,0)]
    [InlineData(0xc100,0xfff9,0,0)]
    [InlineData(0xc100,0x8000,0,0)]
    [InlineData(0xc100,0xbfff,7,1)]
    public void InvalidOrOverlappingPlacementIsRejected(int dll,int graphics,int fixedBank,int graphicsBank)
    {
        Assert.Throws<InvalidDataException>(()=>MariaDisplayLayout.Generate(new(),new(DllAddress:dll,GraphicsAddress:graphics,FixedBank:fixedBank,GraphicsBank:graphicsBank)));
    }
    [Fact]
    public void PaletteAndTerminatorsAreEncoded()
    {
        var tiles = new MariaTileSet(); tiles.EnablePalettes(); tiles.ActivePalette=3;
        var layout=MariaDisplayLayout.Generate(tiles);
        Assert.Equal((3<<5)|31,layout.Lists.Bytes[1]);
        Assert.Equal(0,layout.Lists.Bytes[4]); Assert.Equal(0,layout.Lists.Bytes[5]);
        Assert.Equal(242*3,layout.Dll.Bytes.Length);
    }
}
