using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class MariaPaletteAssetTests
{
    [Fact]
    public void PalettesAreIndependentExceptBackgroundAndRoundTrip()
    {
        var tiles = new MariaTileSet(); tiles.EnablePalettes(); tiles.ActivePalette = 7;
        tiles.SetColor(2, 0x58); tiles.SetColor(0, 0x02);
        Assert.Equal(0x86, tiles.Palettes![0][2]);
        Assert.All(tiles.Palettes, p => Assert.Equal(2, p[0]));
        var saved = MariaTileSet.Parse(tiles.Json());
        Assert.Equal(7, saved.ActivePalette); Assert.Equal(0x58, saved.CurrentColors[2]);
    }
    [Fact]
    public void InvalidSharedBackgroundIsRejected()
    {
        var tiles = new MariaTileSet(); tiles.EnablePalettes(); tiles.Palettes![2][0] = 1;
        Assert.Throws<InvalidDataException>(tiles.Validate);
    }
    [Theory]
    [InlineData("160A", 0xaa)]
    [InlineData("320A", 0xff)]
    public void SelectedPaletteRendersInCore(string mode, int data)
    {
        var tiles = new MariaTileSet { Mode = mode, Tiles = [Enumerable.Repeat((byte)data,8).ToArray()] };
        tiles.EnablePalettes(); tiles.ActivePalette = 7; tiles.SetColor(2, 0x58);
        using var session = new WebSession(); session.Load(new MariaPreviewBuilder().Build(tiles,"palettes"),"palettes",false);
        for (int i = 0; i < 4; i++) session.Step(); session.Present();
        int color = Maria.ApproximateArgb(0x58);
        Assert.Contains(Enumerable.Range(0,session.Frame.Length/4), i => session.Frame[i*4] == (byte)(color >> 16) && session.Frame[i*4+1] == (byte)(color >> 8) && session.Frame[i*4+2] == (byte)color);
    }
}
